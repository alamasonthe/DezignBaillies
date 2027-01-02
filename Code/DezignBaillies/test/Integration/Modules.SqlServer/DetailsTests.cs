using DezignBaillies.Application;
using DezignBaillies.Contracts.Structure;
using SqlServer;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
public class DetailsTests(TemporaryServer server)
{
    private DatabaseAnalysis Analysis { get; set; } = new(new EntityFactory(), new TestLogger());

    [Fact]
    public async Task DetailsOfTablesAndViewsAreRead()
    {
        var structure = await Analysis.GetStructureAsync(server.CreateSettings("Details").ToJson());

        Assert.Equal("""
            Actions
              A: default 1
              foreign FK_A SetDefault NoAction
              foreign FK_B NoAction SetNull
            Children; key generated
              ParentId: default (1)+(1)
              Quantity: default 5
              Bound: default CREATE DEFAULT dbo.Zero AS 0
              Twice: computed [Quantity]*(2)
              foreign generated Cascade NoAction
              foreign FK_Other NoAction NoAction
              unique generated (Label)
              check generated [Quantity]<(100) OR [Label] IS NULL
              check CK_Quantity [Quantity]>(0)
              index IX_Columns ()
              index IX_Computed (Twice)
              index IX_Filtered unique (Quantity desc, Label) where [Quantity]>(1)
              trigger TR_Both After Insert+Delete
              trigger TR_Off After Update off
            history of dbo.Prices
              index ix_history of dbo.Prices (Ended, Started)
            OldRates
              index ix_OldRates (Ended, Started)
            Parents; key PK_Parents
              Id: auto default none
              unique UQ_Parents (Size, Code)
              trigger TR_Hidden After Insert unknown
            Prices; key PK_Prices
            Properties; key PK_Properties
              Id: auto default none
              Twice: computed [OtherId]*(2)
              foreign FK_Disabled NoAction NoAction
              foreign FK_Untrusted NoAction NoAction
              unique UQ_Name (Name)
              check CK_Disabled [OtherId]>(0)
            Rates; key PK_Rates
            view Totals
              index IX_Totals unique (ParentId)
              trigger TR_View InsteadOf Update
            """, Describe(structure), ignoreLineEndingDifferences: true);
        Assert.Equal("CREATE TRIGGER dbo.TR_Both ON dbo.Children AFTER INSERT, DELETE AS SELECT 1",
            structure.Tables.Single(table => table.Name == "Children").Triggers[0].Definition);
        Assert.Equal([(StructureKindEnum.Triggers, ReadingStateEnum.Partial, "SQL Server does not give the text of some of them (1).")],
            structure.UnreadParts!.Select(item => (item.Part, item.State, item.Reason)));
    }

    [Fact]
    public async Task ObjectsThatOnlySqlServerHasAreRead()
    {
        var structure = await Analysis.GetStructureAsync(server.CreateSettings("Details").ToJson());

        Assert.Equal("""
            Sequences: dbo.Numbers | Data type=decimal(10,0) | Start=5 | Increment=2 | Minimum=1 | Maximum=99 | Starts again after the last number=Yes | Cache=10
            Sequences: dbo.Plain | Data type=int | Start=-2147483648 | Increment=1 | Minimum=-2147483648 | Maximum=2147483647 | Starts again after the last number=No | Cache=No
            Synonyms: dbo.Other | Target=[Shop].[sales].[Orders]
            Synonyms: dbo.Own | Target=[dbo].[Parents]
            Types: dbo.Code | Kind=Alias type | Base type=nvarchar(12) | Accepts NULL=No
            Types: dbo.Lines | Kind=Table type | Column Id=int, required, auto-increment, position 1 | Column Code=Code, required, position 2 | Column Price=decimal(9,2), accepts NULL, default 0, position 3 | Column Twice=decimal(11,2), accepts NULL, computed [Price]*(2), position 4 | Index IX_Price=Price descending | Primary key=Id | Unique constraint=Code | Check constraint=[Id]>(0); [Price]>=(0)
            Database triggers: .TR_Database | Enabled=Yes | Events=CREATE_SCHEMA | CREATE TRIGGER TR_Database ON DATABASE FOR CREATE_SCHEMA AS SELECT 5
            Database triggers: .TR_Tables | Enabled=No | Events=CREATE_VIEW; DDL_TABLE_EVENTS | unknown
            Partition functions: .Years | Data type=date | A limit belongs to=The next partition (RIGHT) | Limits=2025-01-01; 2026-01-01
            Partition schemes: .ByYear | Partition function=Years | Filegroups=PRIMARY; PRIMARY; PRIMARY
            """, string.Join("\n", structure.SpecificDatabaseObjects.Select(item =>
                $"{structure.SpecificDatabaseObjectReadings.Single(reading => reading.SpecificDatabaseObjectType == item.SpecificDatabaseObjectType).SpecificDatabaseObjectTypePluralName}: {item.SchemaName}.{item.Name} | "
                + string.Join(" | ", item.Properties.Select(property => $"{property.Name}={property.Value}"))
                + (item.IsDefinitionReadable ? item.Definition is null ? "" : $" | {item.Definition}" : " | unknown"))), ignoreLineEndingDifferences: true);
        Assert.Equal([("Database trigger", "SQL Server does not give the text of some of them (1).")],
            structure.SpecificDatabaseObjectReadings.Where(reading => reading.State != ReadingStateEnum.Complete).Select(reading => (reading.SpecificDatabaseObjectType, reading.Reason)));
    }

    [Fact]
    public async Task PropertiesThatOnlySqlServerHasAreRead()
    {
        var structure = await Analysis.GetStructureAsync(server.CreateSettings("Details").ToJson());

        Assert.Equal("""
            Actions foreign FK_A: Enabled=Yes | All the rows were checked=Yes
            Actions foreign FK_B: Enabled=Yes | All the rows were checked=Yes
            Children key: Index kind=Clustered
            Children.Twice: Calculation is stored=Yes
            Children foreign generated: Enabled=Yes | All the rows were checked=Yes
            Children foreign FK_Other: Enabled=Yes | All the rows were checked=Yes
            Children unique generated: Index kind=Nonclustered
            Children check generated: Enabled=Yes | All the rows were checked=Yes
            Children check CK_Quantity: Enabled=Yes | All the rows were checked=Yes
            Children index IX_Columns: Index kind=Nonclustered columnstore | Enabled=Yes | Included columns=OtherId, Quantity
            Children index IX_Computed: Index kind=Nonclustered | Enabled=No
            Children index IX_Filtered: Index kind=Nonclustered | Enabled=Yes | Included columns=OtherId
            history of dbo.Prices: Current table=dbo.Prices
            history of dbo.Prices index ix_history of dbo.Prices: Index kind=Clustered | Enabled=Yes
            OldRates index ix_OldRates: Index kind=Clustered | Enabled=Yes
            Parents key: Index kind=Clustered
            Parents.Id: Auto-increment start=1 | Auto-increment step=1
            Parents unique UQ_Parents: Index kind=Nonclustered
            Prices: Period columns=Started, Ended | History table=Chosen by the database
            Prices key: Index kind=Clustered
            Properties key: Index kind=Nonclustered
            Properties.Id: Auto-increment start=1000 | Auto-increment step=-5
            Properties.Name: Collation=Latin1_General_BIN
            Properties.Twice: Calculation is stored=No
            Properties foreign FK_Disabled: Enabled=No | All the rows were checked=No
            Properties foreign FK_Untrusted: Enabled=Yes | All the rows were checked=No
            Properties unique UQ_Name: Index kind=Clustered
            Properties check CK_Disabled: Enabled=No | All the rows were checked=No
            Rates: Period columns=Started, Ended | History table=dbo.OldRates
            Rates key: Index kind=Clustered
            IX_Totals: Index kind=Clustered | Enabled=Yes
            """, string.Join("\n", structure.Tables.SelectMany(DescribeProperties)
                .Concat(structure.Views.SelectMany(view => view.Indexes).Select(index => DescribeProperties(index.Name, index)))), ignoreLineEndingDifferences: true);
    }

    [Fact]
    public async Task WhatALimitedLoginCannotSeeIsReported()
    {
        var structure = await Analysis.GetStructureAsync(server.CreateLimitedSettings("Details").ToJson());

        var table = Assert.Single(structure.Tables);
        Assert.All(table.CheckConstraints, constraint => Assert.Null(constraint.CheckClause));
        Assert.Equal(Enum.GetValues<StructureKindEnum>().Where(part => part != StructureKindEnum.SpecificDatabaseObjects), structure.UnreadParts!.Select(item => item.Part));
        var readings = structure.UnreadParts!.Select(item => (item.State, item.Reason))
            .Concat(structure.SpecificDatabaseObjectReadings.Select(reading => (reading.State, reading.Reason))).ToList();
        Assert.All(readings, reading => Assert.Equal(ReadingStateEnum.Partial, reading.State));
        Assert.All(readings, reading => Assert.Contains("VIEW DEFINITION", reading.Reason));
        Assert.Contains("(2)", structure.UnreadParts!.Single(item => item.Part == StructureKindEnum.CheckConstraints).Reason);
        Assert.Contains("the text of some of them", structure.UnreadParts!.Single(item => item.Part == StructureKindEnum.ColumnDefaults).Reason);
    }

    // SQL Server ends the names that it chooses with other characters each time.
    private static string GetName(IConstraint constraint) => constraint.SpecificDatabaseObjectProperties.Any(property => property.ReplacesName) ? "generated" : constraint.Name!;

    private static IEnumerable<string> DescribeProperties(ITable table) => new[]
        {
            DescribeProperties("", table),
            table.PrimaryKey is null ? "" : DescribeProperties(" key", table.PrimaryKey)
        }
        .Concat(table.Columns.Select(item => DescribeProperties($".{item.Name}", item)))
        .Concat(table.ForeignKeys.Select(item => DescribeProperties($" foreign {GetName(item)}", item)))
        .Concat(table.UniqueConstraints.Select(item => DescribeProperties($" unique {GetName(item)}", item)))
        .Concat(table.CheckConstraints.Select(item => DescribeProperties($" check {GetName(item)}", item)))
        .Concat(table.Indexes.Select(item => DescribeProperties($" index {item.Name.Replace(table.Name, GetName(table))}", item)))
        .Where(text => text.Length > 0)
        .Select(text => GetName(table) + text);

    // GetName already tells that the name of a constraint is generated.
    private static string DescribeProperties(string name, ISpecificDetails item)
    {
        var properties = item.SpecificDatabaseObjectProperties.Where(property => item is not IConstraint || !property.ReplacesName).ToList();
        return properties.Count == 0 ? "" : $"{name}: {string.Join(" | ", properties.Select(property => $"{property.Name}={property.Value}"))}";
    }

    // The name of a history table contains a number that changes each time.
    private static string GetName(ITable table) => table.SpecificDatabaseObjectProperties.FirstOrDefault(property => property.ReplacesName) is { } current ? $"history of {current.Value}" : table.Name;

    private static string Describe(IDatabaseStructure structure) => string.Join("\n",
        [
            .. structure.Tables.Select(table => string.Join("\n  ",
                [
                    $"{GetName(table)}{(table.PrimaryKey is null ? "" : $"; key {GetName(table.PrimaryKey)}")}",
                    .. table.Columns.Where(column => column.ColumnDefault is not null || column.IsGenerated || column.IsAutoIncrement)
                        .Select(column => $"{column.Name}: {(column.IsAutoIncrement ? "auto " : "")}{(column.IsGenerated ? $"computed {column.GenerationExpression}" : $"default {column.ColumnDefault ?? "none"}")}"),
                    .. table.ForeignKeys.Select(key => $"foreign {GetName(key)} {key.DeleteRule} {key.UpdateRule}"),
                    .. table.UniqueConstraints.Select(constraint => $"unique {GetName(constraint)} {GetNames(constraint.Columns)}"),
                    .. table.CheckConstraints.Select(constraint => $"check {GetName(constraint)} {constraint.CheckClause ?? "unknown"}"),
                    .. DescribeIndexes(table.Indexes).Select(text => text.Replace(table.Name, GetName(table))),
                    .. DescribeTriggers(table.Triggers)
                ])),
            .. structure.Views.Select(view =>
                string.Join("\n  ", [$"view {view.Name}", .. DescribeIndexes(view.Indexes), .. DescribeTriggers(view.Triggers)]))
        ]);

    private static string GetNames(IEnumerable<IColumn> columns) => $"({string.Join(", ", columns.Select(column => column.Name))})";

    private static IEnumerable<string> DescribeIndexes(IEnumerable<IIndex> indexes) => indexes.Select(index =>
        $"index {index.Name}{(index.IsUnique ? " unique" : "")} ({string.Join(", ", index.Columns
            .Select(item => $"{item.Column?.Name ?? $"[{item.Expression}]"}{(item.IsDescending ? " desc" : "")}"))}){(index.IsFiltered ? $" where {index.FilterCondition}" : "")}");

    private static IEnumerable<string> DescribeTriggers(IEnumerable<ITrigger> triggers) => triggers.Select(trigger =>
        $"trigger {trigger.Name} {trigger.ActionTiming} {string.Join("+", trigger.Events)}{(trigger.IsEnabled ? "" : " off")}{(trigger.Definition is null ? " unknown" : "")}");
}
