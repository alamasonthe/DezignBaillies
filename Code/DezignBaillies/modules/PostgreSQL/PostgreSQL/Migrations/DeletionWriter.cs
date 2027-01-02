using DezignBaillies.Contracts.Structure;

namespace PostgreSQL.Migrations;

/// <summary>Writes the deletions, which are only comments. What uses another object comes before it.</summary>
internal class DeletionWriter(MigrationPlan plan)
{
    internal IEnumerable<MigrationCommand> GetCommands() =>
    [
        .. GetRemoved(SpecificDatabaseObjectTypeNames.EventTrigger).Select(item => MigrationCommand.CreateInactive($"Delete the event trigger {SqlText.Quote(item.Name)}", $"DROP EVENT TRIGGER {SqlText.Quote(item.Name)};")),
        .. GetParts(),
        .. MigrationStep.Order(GetSteps().ToList()).Reverse().SelectMany(step => step.Commands),
        .. GetFreeSequences(),
        .. GetRemoved(SpecificDatabaseObjectTypeNames.Extension).Select(item => MigrationCommand.CreateInactive($"Delete the extension {SqlText.Quote(item.Name)}", $"DROP EXTENSION {SqlText.Quote(item.Name)};"))
    ];

    private IEnumerable<ISpecificDatabaseObject> GetRemoved(string kind) => plan.Changes.Where(change => change.Reference is null && change.Difference.SpecificDatabaseObjectType == kind).Select(change => (ISpecificDatabaseObject)change.Compared!);

    // The foreign keys come first, because they need the keys of the other tables.
    private IEnumerable<MigrationCommand> GetParts()
    {
        var sources = plan.GetRemoved<object>().Select(change => change.Compared!).ToHashSet(ReferenceEqualityComparer.Instance);
        return MigrationPlan.GetTables(plan.Compared).Concat<object>(MigrationPlan.GetViews(plan.Compared)).SelectMany(plan.GetParts).Where(part => sources.Contains(part.Source))
            .OrderByDescending(part => part.Source is IForeignKey).ThenByDescending(part => part.IsLate)
            .Select(part => MigrationCommand.CreateInactive($"Delete the {part.Kind.ToLowerInvariant()} {SqlText.Quote(part.Name)} of {part.OwnerName}", part.Deletion,
                part.Source is ISpecificDatabaseObject && part.Kind == "Policy" ? new MigrationWarning("The users can see other rows without this policy.") : null));
    }

    private MigrationCommand DeleteColumn(ITable table, IColumn column)
    {
        var name = $"{SqlText.Quote(column.Name)} of {SqlText.GetName(table)}";
        var parts = plan.GetParts(table).Where(part => SqlText.MentionsColumn(part.Creation, column.Name)).Select(part => part.Name).ToList();
        var users = MigrationPlan.GetViews(plan.Compared).Concat(MigrationPlan.GetRoutines(plan.Compared))
            .Where(module => module.Dependencies?.ColumnUsages.TryGetValue(table, out var columns) == true && columns?.Contains(column) != false
                && (!plan.IsChosen(module) || SqlText.MentionsColumn(plan.GetFinal(module).Definition, column.Name))).Select(module => SqlText.GetName(module.SchemaName, module.Name)).ToList();
        return MigrationCommand.CreateInactive($"Delete the column {name}{(users.Count == 0 ? "" : $". First delete or change what uses it: {string.Join(", ", users)}")}",
            $"ALTER TABLE {SqlText.GetName(table)} DROP COLUMN {SqlText.Quote(column.Name)};",
            column.IsGenerated ? null : new MigrationWarning("All the values of this column are lost.", true),
            parts.Count == 0 ? null : new MigrationWarning($"These parts of the table use it, and PostgreSQL deletes some of them with it: {SqlText.Join(parts)}."));
    }

    private IEnumerable<MigrationStep> GetSteps()
    {
        foreach (var kind in new[] { SpecificDatabaseObjectTypeNames.Type, SpecificDatabaseObjectTypeNames.Sequence })
        {
            foreach (var item in GetRemoved(kind))
                yield return CreateStep(item, item.SchemaName, item.Name, $"Delete the {kind.ToLowerInvariant()} {SqlText.GetName(item.SchemaName, item.Name)}{GetUsers(item.SchemaName, item.Name)}", $"DROP {kind.ToUpperInvariant()} {SqlText.GetName(item.SchemaName, item.Name)};");
        }
        foreach (var columns in plan.GetRemoved<IColumn>().GroupBy(change => (ITable)change.Difference.ComparedOwner!, change => (IColumn)change.Compared!))
        {
            // PostgreSQL refuses to delete a column that a view still uses.
            yield return new MigrationStep
            {
                SchemaName = columns.Key.SchemaName,
                Name = columns.Key.Name,
                References = string.Join('\n', columns.Select(plan.GetReferences)),
                Commands = columns.OrderByDescending(column => column.IsGenerated).Select(column => DeleteColumn(columns.Key, column)).ToList()
            };
        }
        foreach (var module in plan.GetRemoved<IDependentObject>().Select(change => (IDependentObject)change.Compared!).OrderBy(module => module is IView))
        {
            var name = module is IView ? module.Name : new RoutineText(module).Name;
            yield return CreateStep(module, module.SchemaName, name, $"Delete: {ModuleWriter.GetDescription(module)}{GetUsers(module.SchemaName, name)}", ModuleWriter.GetDeletion(module));
        }

        var removed = plan.GetRemoved<ITable>().Select(change => (ITable)change.Compared!).ToList();
        foreach (var table in removed)
        {
            var name = SqlText.GetName(table);
            var keys = MigrationPlan.GetTables(plan.Compared).Where(item => item != table).SelectMany(item => item.ForeignKeys.Where(key => key.ReferencedTable == table).Select(key => (Table: item, Key: key))).ToList();

            // Two deleted tables can reference each other. The key can already be deleted with its table.
            var sql = string.Concat(keys.Where(item => removed.Contains(item.Table))
                .Select(item => $"ALTER TABLE IF EXISTS {SqlText.GetName(item.Table)} DROP CONSTRAINT IF EXISTS {SqlText.Quote(item.Key.Name!)};\n"));
            var others = keys.Where(item => !removed.Contains(item.Table)).Select(item => item.Key.Name!).ToList();
            var step = CreateStep(table, table.SchemaName, table.Name, $"Delete the table {name}{(others.Count == 0 ? "" : $". First delete the foreign keys that reference it: {SqlText.Join(others)}")}{GetUsers(table.SchemaName, table.Name)}",
                $"{sql}DROP TABLE {name};", new MigrationWarning("All the rows of this table are lost.", true));
            step.References += $"\n{string.Join('\n', plan.GetParts(table).Select(part => part.Creation))}";
            yield return step;
        }
    }

    // The deletion can be tried alone, without the ones that come before it.
    private string GetUsers(string? schemaName, string name)
    {
        var users = MigrationPlan.GetTables(plan.Compared).Select(table => (Source: (object)table, Name: SqlText.GetName(table)))
            .Concat(MigrationPlan.GetViews(plan.Compared).Concat(MigrationPlan.GetRoutines(plan.Compared)).Select(module => (Source: (object)module, Name: SqlText.GetName(module.SchemaName, module.Name))))
            .Where(item => item.Name != SqlText.GetName(schemaName, name) && SqlText.Mentions(plan.GetReferences(plan.GetFinal(item.Source)), schemaName, name)).Select(item => item.Name).ToList();
        return users.Count == 0 ? "" : $". Used here by {string.Join(", ", users)}: delete or change them first";
    }

    private MigrationStep CreateStep(object source, string? schemaName, string name, string description, string sql, MigrationWarning? warning = null) => new()
    {
        SchemaName = schemaName,
        Name = name,
        References = plan.GetReferences(source),
        Commands = [MigrationCommand.CreateInactive(description, sql, warning)]
    };

    // The sequences of the "serial" columns that are numbered in another way after the script.
    private IEnumerable<MigrationCommand> GetFreeSequences()
    {
        var columns = plan.Changes.Where(change => change is { Compared: IColumn { } present, Reference: IColumn final } && ColumnText.IsSerial(present)
            && SqlText.FindSequence(present.ColumnDefault) != SqlText.FindSequence(final.ColumnDefault)).Select(change => (IColumn)change.Compared!);
        return columns.Select(column => SqlText.FindSequence(column.ColumnDefault)!)
            .Select(name => MigrationCommand.CreateInactive($"Delete the sequence {name}, which no longer gives numbers to its column", $"DROP SEQUENCE {name};"));
    }
}
