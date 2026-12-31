using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Structure;

namespace PostgreSQL.Migrations;

/// <summary>Writes the tables with their columns and their parts, and the parts of the views.</summary>
internal class TableWriter(MigrationPlan plan, RebuiltObjects rebuilt)
{
    #region Removed for a moment

    /// <summary>What can use any other object is removed first: foreign keys, triggers, rules and policies.</summary>
    internal IList<MigrationCommand> RemoveLateParts() => MigrationPlan.GetTables(plan.Compared).Concat<object>(MigrationPlan.GetViews(plan.Compared).Where(view => !rebuilt.Modules.Contains(view)))
        .SelectMany(plan.GetParts).Where(part => part.IsLate && rebuilt.Parts.Contains(part.Source)).Select(Remove).ToList();

    internal IEnumerable<MigrationStep> RemoveOtherParts()
    {
        foreach (var table in MigrationPlan.GetTables(plan.Compared))
        {
            var name = SqlText.GetName(table);
            var parts = plan.GetParts(table).Where(part => !part.IsLate && rebuilt.Parts.Contains(part.Source)).ToList();
            var columns = table.Columns.Where(column => !plan.IsInherited(table, column.Name)).ToList();
            var computed = columns.Where(rebuilt.ComputedColumns.Contains).ToList();
            var defaults = columns.Where(rebuilt.Defaults.Contains).ToList();
            yield return new MigrationStep
            {
                SchemaName = table.SchemaName,
                Name = table.Name,
                References = string.Join('\n', parts.Select(part => part.Creation).Concat(computed.Concat(defaults).Select(ColumnText.GetDefinition))),
                Commands =
                [
                    .. parts.AsEnumerable().Reverse().Select(Remove),
                    .. computed.Select(column => MigrationCommand.Create($"Computed column {SqlText.Quote(column.Name)} of {name}, created again below", $"ALTER TABLE {name} DROP COLUMN {SqlText.Quote(column.Name)};",
                        new MigrationWarning("The permissions and the comments of this column are lost."))),
                    .. defaults.Select(column => MigrationCommand.Create($"Default of the column {SqlText.Quote(column.Name)} of {name}, removed because it prevents a change: {column.DefaultExpression}",
                        $"ALTER TABLE {name} ALTER COLUMN {SqlText.Quote(column.Name)} DROP DEFAULT;"))
                ]
            };
        }

        foreach (var view in MigrationPlan.GetViews(plan.Compared).Where(view => !rebuilt.Modules.Contains(view)))
            yield return new MigrationStep { SchemaName = view.SchemaName, Name = view.Name, Commands = plan.GetParts(view).Where(part => !part.IsLate && rebuilt.Parts.Contains(part.Source)).Select(Remove).ToList() };
    }

    private static MigrationCommand Remove(TablePart part) => MigrationCommand.Create($"{part.Description}, created again below", part.Deletion);

    #endregion

    #region Tables

    internal IEnumerable<MigrationStep> GetSteps() => plan.GetNew<ITable>().Select(Create).Concat(MigrationPlan.GetTables(plan.Compared).Select(Change));

    /// <summary>One table alone, as it is.</summary>
    internal IEnumerable<MigrationCommand> GetCreation(ITable table)
    {
        var name = SqlText.GetName(table);
        if (SqlText.GetProperty(table, PropertyNames.Kind) == PropertyNames.ForeignTable)
            return [MigrationCommand.CreateOmission($"Table {name} is a foreign table, and the analysis does not read its server and its options.")];

        var parts = plan.GetParts(table);
        return
        [
            .. Create(table).Commands,
            .. parts.Where(part => part.Source is IForeignKey).SelectMany(part => GetCreation(part, false)),
            .. parts.Where(part => part.IsLate && part.Source is not IForeignKey).Select(part => MigrationCommand.CreateOmission($"{part.Description}: this script only creates the table.")),
            .. GetUnreadParts(table).Select(text => MigrationCommand.CreateOmission($"{text} of {name}: its SQL text was not read."))
        ];
    }

    private static IEnumerable<string> GetUnreadParts(ITable table) => table.CheckConstraints.Where(item => item.Expression is null).Select(item => $"Check constraint {SqlText.Quote(item.Name ?? "")}")
        .Concat(table.Indexes.Where(item => item.Definition is null).Select(item => $"Index {SqlText.Quote(item.Name)}"))
        .Concat(table.Triggers.Where(item => item.Definition is null).Select(item => $"Trigger {SqlText.Quote(item.Name)}"))
        .Concat(table.Columns.Where(item => item is { IsComputed: true, ComputedExpression: null }).Select(item => $"Calculation of the column {SqlText.Quote(item.Name)}"));

    private MigrationStep Create(ITable table)
    {
        var name = SqlText.GetName(table);
        var partitionOf = SqlText.GetProperty(table, PropertyNames.PartitionOf);
        var parents = MigrationPlan.GetParents(table, plan.Reference);
        var parts = plan.GetParts(table).Where(part => !part.IsLate && !(partitionOf is not null && part.Source is IPrimaryKey && parents.Any(parent => parent.PrimaryKey is not null))).ToList();
        var inside = parts.Where(part => part.ConstraintText is { } text && !text.EndsWith(" NOT VALID", StringComparison.Ordinal) && part.Source is not ISpecificObject).ToList();
        var constraints = inside.Select(part => $"CONSTRAINT {SqlText.Quote(part.Name)} {part.ConstraintText}");
        var lines = (partitionOf is null ? table.Columns.Select(ColumnText.GetDefinition) : []).Concat(constraints).ToList();
        var list = $"\n(\n    {string.Join(",\n    ", lines)}\n)";
        var sql = $"CREATE {(SqlText.GetProperty(table, PropertyNames.SafeAfterCrash) is null ? "" : "UNLOGGED ")}TABLE {name}"
            + (partitionOf is null ? lines.Count == 0 ? " ()" : list : $" PARTITION OF {partitionOf}{(lines.Count == 0 ? "" : list)} {SqlText.GetProperty(table, PropertyNames.PartitionRows)}")
            + (SqlText.GetProperty(table, PropertyNames.InheritsFrom) is { } inherited ? $" INHERITS ({inherited})" : "")
            + (SqlText.GetProperty(table, PropertyNames.PartitionKey) is { } key ? $" PARTITION BY {key}" : "")
            + (SqlText.GetProperty(table, PropertyNames.StorageOptions) is { } options ? $" WITH ({GetOptions(options)})" : "") + ";";

        var serials = partitionOf is null ? table.Columns.Where(ColumnText.IsSerial).ToList() : [];
        return new MigrationStep
        {
            SchemaName = table.SchemaName,
            Name = table.Name,
            References = plan.GetReferences(table),
            Commands =
            [
                .. serials.Where(column => !plan.HasSequence(column)).Select(column => MigrationCommand.Create($"Sequence of the column {SqlText.Quote(column.Name)} of {name}", ColumnText.GetSequenceCreation(column))),
                MigrationCommand.Create($"Table {name}", sql),
                .. serials.Select(column => MigrationCommand.Create($"The sequence belongs to the column {SqlText.Quote(column.Name)} of {name}", ColumnText.GetSequenceOwner(column, name))),
                .. partitionOf is null ? [] : GetOwnRules(table, parents, name),
                .. parts.Except(inside).SelectMany(part => GetCreation(part, false)),
                .. GetRowSecurity(table) is { } security ? [MigrationCommand.Create($"Row security of {name}", $"ALTER TABLE {name} {security};")] : Array.Empty<MigrationCommand>()
            ]
        };
    }

    // A partition receives the columns of its table, but can have other defaults and refuse more empty values.
    private static IEnumerable<MigrationCommand> GetOwnRules(ITable table, IList<ITable> parents, string name)
    {
        foreach (var column in table.Columns)
        {
            var parent = parents.SelectMany(item => item.Columns).FirstOrDefault(item => item.Name == column.Name);
            if (parent is null)
                continue;
            if (parent.DefaultExpression != column.DefaultExpression)
                yield return MigrationCommand.Create($"Default of the column {SqlText.Quote(column.Name)} of {name}",
                    $"ALTER TABLE {name} ALTER COLUMN {SqlText.Quote(column.Name)} {(column.DefaultExpression is null ? "DROP DEFAULT" : $"SET DEFAULT {column.DefaultExpression}")};");
            if (parent.IsNullable && !column.IsNullable)
                yield return MigrationCommand.Create($"Column {SqlText.Quote(column.Name)} of {name} is required", $"ALTER TABLE {name} ALTER COLUMN {SqlText.Quote(column.Name)} SET NOT NULL;");
        }
    }

    // PostgreSQL gives the options without quotation marks, for example "fillfactor=70".
    private static string GetOptions(string options) => string.Join(", ", GetOptionList(options).Select(option => $"{option.Name} = {SqlText.GetText(option.Value)}"));

    private static IList<(string Name, string Value)> GetOptionList(string? options) =>
        SqlText.Split(options).Select(option => option.Split('=', 2)).Select(parts => (parts[0], parts.Length > 1 ? parts[1] : "true")).ToList();

    private static string? GetRowSecurity(ITable table) => SqlText.GetProperty(table, PropertyNames.RowSecurity) is not { } value ? null
        : value == PropertyNames.ForcedRowSecurity ? "ENABLE ROW LEVEL SECURITY, FORCE ROW LEVEL SECURITY" : "ENABLE ROW LEVEL SECURITY";

    private MigrationStep Change(ITable table)
    {
        var parts = plan.GetParts(table).Where(part => !part.IsLate).ToList();
        IList<MigrationCommand> commands =
        [
            .. new ColumnWriter(plan, rebuilt, table).GetCommands(),
            .. ChangeProperties(table),
            .. ChangeParts(parts, plan.GetNewParts(table).Where(part => !part.IsLate), false)
        ];

        // The partitions and the inherited tables come after the ones that give them their columns.
        var parents = MigrationPlan.GetParents(table, plan.Compared).Select(SqlText.GetName);
        return new MigrationStep { SchemaName = table.SchemaName, Name = table.Name, Commands = commands, References = string.Join('\n', commands.Select(command => command.Sql).Concat(parents)) };
    }

    private IEnumerable<MigrationCommand> ChangeProperties(ITable table)
    {
        if (plan.Changes.FirstOrDefault(change => change.Compared == table) is not { Reference: ITable reference } change)
            yield break;

        var name = SqlText.GetName(table);
        foreach (var property in change.Difference.Properties.Where(property => property.State == PropertyStateEnum.Different))
        {
            var (propertyName, wanted, present) = DifferenceText.GetTableProperty(property, change.Difference);
            if (propertyName == PropertyNames.SafeAfterCrash)
                yield return wanted is null ? MigrationCommand.Create($"The rows of {name} are safe after a crash", $"ALTER TABLE {name} SET LOGGED;")
                    : MigrationCommand.Create($"The rows of {name} are no longer safe after a crash, as in the model", $"ALTER TABLE {name} SET UNLOGGED;",
                        new MigrationWarning("After a crash of the server, PostgreSQL empties this table.", true));
            else if (propertyName == PropertyNames.RowSecurity)
                yield return MigrationCommand.Create($"Row security of {name}: {present ?? "disabled"} becomes {wanted ?? "disabled"}",
                    $"ALTER TABLE {name} {GetRowSecurity(reference) switch
                    {
                        null => "DISABLE ROW LEVEL SECURITY, NO FORCE ROW LEVEL SECURITY",
                        "ENABLE ROW LEVEL SECURITY" => "ENABLE ROW LEVEL SECURITY, NO FORCE ROW LEVEL SECURITY",
                        var security => security
                    }};",
                    new MigrationWarning(wanted is null ? "Everyone who can read this table will see all its rows. Check that you really want it."
                        : "Without a policy that allows them, the users no longer see the rows. Check the policies of this table."));
            else if (propertyName == PropertyNames.StorageOptions)
                yield return ChangeOptions(name, wanted, present);
            else
                yield return MigrationCommand.CreateOmission($"Table {name}: {propertyName} ({present ?? "none"} here, {wanted ?? "none"} in the model). "
                    + (property.Property == ComparedPropertyEnum.ColumnOrder ? "PostgreSQL cannot move a column." : "It needs another table, or a decision about its rows that the script does not take."));
        }
    }

    private static MigrationCommand ChangeOptions(string name, string? wantedOptions, string? presentOptions)
    {
        var (wanted, present) = (GetOptionList(wantedOptions), GetOptionList(presentOptions));
        var removed = present.Select(option => option.Name).Except(wanted.Select(option => option.Name)).ToList();
        var sql = (wanted.Count == 0 ? "" : $"ALTER TABLE {name} SET ({GetOptions(wantedOptions!)});\n") + (removed.Count == 0 ? "" : $"ALTER TABLE {name} RESET ({string.Join(", ", removed)});");
        return MigrationCommand.Create($"Storage options of {name}: {presentOptions ?? "none"} becomes {wantedOptions ?? "none"}", sql.TrimEnd());
    }

    #endregion

    #region Parts

    /// <param name="isOwnerRebuilt">The table or the view was deleted, so all its parts must be created again.</param>
    internal IEnumerable<MigrationCommand> ChangeParts(IEnumerable<TablePart> present, IEnumerable<TablePart> added, bool isOwnerRebuilt) => present.SelectMany(part =>
    {
        var final = plan.GetFinal(part);
        if (isOwnerRebuilt || rebuilt.Parts.Contains(part.Source))
            return GetCreation(final, final.Creation != part.Creation);
        if (!plan.IsChosen(part.Source))
            return [];
        return RebuiltObjects.IsRenamed(part, final)
            ? [MigrationCommand.Create($"New name of the {part.Kind.ToLowerInvariant()} of {part.OwnerName}", $"ALTER TABLE {part.OwnerName} RENAME CONSTRAINT {SqlText.Quote(part.Name)} TO {SqlText.Quote(final.Name)};")]
            : [MigrationCommand.Create($"{part.Description} is {(final.Disabling is null ? "enabled" : "disabled")} in the model", final.Disabling ?? final.Enabling!)];
    }).Concat(added.SelectMany(part => GetCreation(part, true)));

    /// <param name="isRisky">The part is different and there can already be rows.</param>
    private static IEnumerable<MigrationCommand> GetCreation(TablePart part, bool isRisky)
    {
        yield return MigrationCommand.Create(part.Description, part.Creation, part.Risk is { } risk && (isRisky || part.Kind == "Policy") ? new MigrationWarning(risk) : null);
        if (part.Disabling is { } disabling)
            yield return MigrationCommand.Create($"{part.Description} is disabled in the model", disabling);
        if (part.Source is IIndex index && SqlText.GetProperty(index, PropertyNames.CanBeUsed) == "No")
            yield return MigrationCommand.CreateOmission($"{part.Description}: PostgreSQL cannot use it in the model, because its creation was not finished. Here it is complete.");
    }

    /// <summary>The foreign keys, the triggers, the rules and the policies.</summary>
    internal IEnumerable<MigrationCommand> GetLateCommands(bool isForeignKey)
    {
        IEnumerable<object> created = [.. plan.GetNew<ITable>(), .. plan.GetNew<IView>()];
        foreach (var part in created.SelectMany(plan.GetParts).Where(IsWanted))
        {
            // The other parts are differences of their own, so the plan already refused the ones that cannot work.
            if (plan.GetPartObstacle(part, null) is { } reason)
                yield return MigrationCommand.CreateOmission($"{part.Description}: {reason}");
            else
            {
                foreach (var command in GetCreation(part, false))
                    yield return command;
            }
        }

        IEnumerable<object> present = [.. MigrationPlan.GetTables(plan.Compared), .. MigrationPlan.GetViews(plan.Compared)];
        foreach (var owner in present)
        {
            foreach (var command in ChangeParts(plan.GetParts(owner).Where(IsWanted), plan.GetNewParts(owner).Where(IsWanted), rebuilt.Modules.Contains(owner)))
                yield return command;
        }

        bool IsWanted(TablePart part) => part.IsLate && part.Source is IForeignKey == isForeignKey;
    }

    #endregion
}
