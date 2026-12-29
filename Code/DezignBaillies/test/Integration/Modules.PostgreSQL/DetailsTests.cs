using DezignBaillies.Application;
using DezignBaillies.Contracts.Databases;
using PostgreSQL;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
public class DetailsTests(TemporaryServer server)
{
    private DatabaseAnalysis Analysis { get; set; } = new(new EntityFactory(), new TestLogger());

    [Fact]
    public async Task DetailsOfTablesAndViewsAreRead()
    {
        var structure = await Analysis.ExtractStructureAsync(server.CreateSettings("details").ToJson());

        Assert.Equal("""
            children; key children_pkey
              id: auto default nextval('public.children_id_seq'::regclass)
              parent_id: default (1 + 1)
              quantity: default 5
              twice: computed (other_id * 2)
              number: default nextval('public.shared'::regclass)
              foreign children_parent_id_fkey Cascade NoAction
              foreign fk_other Restrict SetNull
              unique children_label_key (label)
              check children_check ((label <> ''::text) OR (other_id IS NULL))
              check ck_quantity ((quantity)::integer < 100)
              index ix_filtered unique ([lower(label)] desc, other_id) where (other_id > 1)
              index ix_hash (label)
              trigger tr_before Before Insert+Update
              trigger tr_empty After Truncate
              trigger tr_off After Delete off
            events
              unique uq_events (year, kind)
              check ck_kind (kind <> ''::text)
              index ix_kind (kind)
              trigger tr_events After Insert
            events_2026
              check ck_own (kind <> 'x'::text)
              index ix_own (year)
            parents; key parents_pkey
              id: auto default none
              unique uq_parents (size, code)
            view names
              trigger tr_view InsteadOf Insert
            view totals
              index ix_totals unique (parent_id)
            """, Describe(structure), ignoreLineEndingDifferences: true);
        Assert.Equal("CREATE TRIGGER tr_before BEFORE INSERT OR UPDATE OF label ON public.children FOR EACH ROW WHEN ((new.other_id > 1)) EXECUTE FUNCTION public.react('x')",
            structure.Schemas[0].Tables.Single(table => table.Name == "children").Triggers[0].Definition);
        Assert.Equal(Enum.GetValues<StructureKindEnum>().Length, structure.Readings.Count);
        Assert.All([StructureKindEnum.SpecificObjects, StructureKindEnum.SpecificProperties], kind => Assert.Equal(ReadingStateEnum.NotRead, structure.Readings[kind].State));
        Assert.All(structure.Readings.Where(item => item.Key is not (StructureKindEnum.SpecificObjects or StructureKindEnum.SpecificProperties)).Select(item => item.Value), reading => Assert.Equal((ReadingStateEnum.Complete, null), (reading.State, reading.Reason)));

        var limited = await Analysis.ExtractStructureAsync(server.CreateLimitedSettings("details").ToJson());
        Assert.Equal(Describe(structure), Describe(limited));
    }

    // PostgreSQL does not tell who chose the name.
    private static string GetName(string? name, bool? isGenerated)
    {
        Assert.Null(isGenerated);
        return name!;
    }

    private static string Describe(IDatabaseStructure structure) => string.Join("\n",
        [
            .. structure.Schemas.SelectMany(schema => schema.Tables).Select(table => string.Join("\n  ",
                [
                    $"{table.Name}{(table.PrimaryKey is null ? "" : $"; key {GetName(table.PrimaryKey.Name, table.PrimaryKey.IsNameGenerated)}")}",
                    .. table.Columns.Where(column => column.DefaultExpression is not null || column.IsComputed || column.IsAutoIncrement)
                        .Select(column => $"{column.Name}: {(column.IsAutoIncrement ? "auto " : "")}{(column.IsComputed ? $"computed {column.ComputedExpression}" : $"default {column.DefaultExpression ?? "none"}")}"),
                    .. table.ForeignKeys.Select(key => $"foreign {GetName(key.Name, key.IsNameGenerated)} {key.DeleteAction} {key.UpdateAction}"),
                    .. table.UniqueConstraints.Select(constraint => $"unique {GetName(constraint.Name, constraint.IsNameGenerated)} {GetNames(constraint.Columns)}"),
                    .. table.CheckConstraints.Select(constraint => $"check {GetName(constraint.Name, constraint.IsNameGenerated)} {constraint.Expression ?? "unknown"}"),
                    .. DescribeIndexes(table.Indexes),
                    .. DescribeTriggers(table.Triggers)
                ])),
            .. structure.Schemas.SelectMany(schema => schema.Views).Select(view =>
                string.Join("\n  ", [$"view {view.Name}", .. DescribeIndexes(view.Indexes), .. DescribeTriggers(view.Triggers)]))
        ]);

    private static string GetNames(IEnumerable<IColumn> columns) => $"({string.Join(", ", columns.Select(column => column.Name))})";

    private static IEnumerable<string> DescribeIndexes(IEnumerable<IIndex> indexes) => indexes.Select(index =>
        $"index {index.Name}{(index.IsUnique ? " unique" : "")} ({string.Join(", ", index.Columns
            .Select(item => $"{item.Column?.Name ?? $"[{item.Expression}]"}{(item.IsDescending ? " desc" : "")}"))}){(index.IsFiltered ? $" where {index.FilterExpression}" : "")}");

    private static IEnumerable<string> DescribeTriggers(IEnumerable<ITrigger> triggers) => triggers.Select(trigger =>
        $"trigger {trigger.Name} {trigger.Timing} {string.Join("+", trigger.Events)}{(trigger.IsEnabled ? "" : " off")}{(trigger.Definition is null ? " unknown" : "")}");
}
