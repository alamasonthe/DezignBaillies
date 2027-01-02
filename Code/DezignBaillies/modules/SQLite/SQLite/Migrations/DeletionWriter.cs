using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Structure;

namespace SQLite.Migrations;

/// <summary>Writes, as comments, the deletion of what only the compared database has.</summary>
internal class DeletionWriter(MigrationPlan plan, MigrationScript script, TableWriter tables)
{
    internal void Write()
    {
        var parts = plan.Differences.Where(difference => difference.State == DifferenceEnum.OnlyInCompared
            && difference is { ComparedOwner: ITable, ComparedObject: IColumn or IPrimaryKey or IForeignKey or IUniqueConstraint or ICheckConstraint });
        foreach (var group in parts.GroupBy(difference => (ITable)difference.ComparedOwner!))
            DeleteParts(group.Key, group.ToList());

        // They can already be deleted with a column.
        foreach (var difference in plan.GetRemoved<IIndex>())
            Delete("Index", difference.Name, $" of {SqlText.Quote(difference.OwnerName ?? "")}", "IF EXISTS ");
        foreach (var difference in plan.GetRemoved<ITrigger>())
            Delete("Trigger", difference.Name, $" of {SqlText.Quote(difference.OwnerName ?? "")}", "IF EXISTS ");
        foreach (var difference in plan.GetRemoved<IView>())
            Delete("View", difference.Name, "", "", GetUseWarning(FindUsers([difference.Name]).Where(name => name != difference.Name)));
        foreach (var difference in plan.GetRemoved<ITable>())
            Delete("Table", difference.Name, "", "", new MigrationWarning("All the rows of this table are lost.", true), GetUseWarning(FindUsers([difference.Name])
                .Concat(plan.Tables.Where(change => change.Present != difference.ComparedObject && change.After.ForeignKeys.Any(key => SqlText.AreSame(key.ReferencedTable.Name, difference.Name))).Select(change => change.Present.Name))));
    }

    private void Delete(string kind, string name, string owner, string condition, params IList<MigrationWarning?> warnings) =>
        script.AddInactive($"Delete the {kind.ToLowerInvariant()} {SqlText.Quote(name)}{owner}",
            [new($"DROP {kind.ToUpperInvariant()} {condition}{SqlText.Quote(name)};"), MigrationCommand.CreateExistenceCheck($"The {kind.ToLowerInvariant()} {name} is deleted", kind.ToLowerInvariant(), name, false)], warnings);

    private static MigrationWarning? GetUseWarning(IEnumerable<string> names) => names.Distinct().ToList() is { Count: > 0 } users
        ? new($"These objects seem to use what is deleted, and can stop working: {SqlText.Join(users)}.") : null;

    // The views and the triggers whose text contains all these names.
    private IEnumerable<string> FindUsers(IList<string> names)
    {
        var removed = plan.GetRemoved<IView>().Concat(plan.GetRemoved<ITrigger>()).Select(difference => difference.ComparedObject).ToHashSet();
        var views = MigrationPlan.GetViews(plan.Compared).Where(view => !removed.Contains(view)).ToList();
        return views.Select(plan.GetFinal).Where(view => names.All(name => SqlText.Uses(view.Definition, name))).Select(view => view.Name)
            .Concat(views.SelectMany(view => view.Triggers).Concat(MigrationPlan.GetTables(plan.Compared).SelectMany(table => table.Triggers)).Where(trigger => !removed.Contains(trigger))
                .Select(plan.GetFinal).Where(trigger => names.All(name => SqlText.Uses(trigger.Definition, name))).Select(trigger => trigger.Name));
    }

    #region Columns, keys and constraints

    // SQLite deletes almost none of them alone, so the table is created again once, without all of them.
    private void DeleteParts(ITable table, IList<IDatabaseObjectDifference> differences)
    {
        if ((MigrationPlan.IsVirtual(table) ? "SQLite cannot change a virtual table." : plan.GetRebuildObstacle(table)) is { } obstacle)
        {
            foreach (var difference in differences)
                Omit(difference, obstacle);
            return;
        }

        var before = plan.Tables.Single(change => change.Present == table).After;
        var after = before.Copy();
        var deleted = new List<IDatabaseObjectDifference>();
        foreach (var difference in differences.Where(difference => difference.ComparedObject is not IColumn).Concat(differences.Where(difference => difference.ComparedObject is IColumn).OrderBy(difference => !((IColumn)difference.ComparedObject!).IsGenerated)))
        {
            var next = after.Copy();
            if (Remove(next, difference.ComparedObject!) is { } reason)
            {
                Omit(difference, reason);
                continue;
            }
            after = next;
            deleted.Add(difference);
        }
        if (deleted.Count == 0)
            return;

        var commands = tables.GetRebuild(before, after);
        foreach (var definition in after.Indexes.Select(index => index.Definition).Concat(after.Triggers.Select(trigger => trigger.Definition)))
            commands.Add(ObjectWriter.GetCreation(definition));
        commands.Add(after.CreatePartsCheck($"The keys of {after.Name} are there"));
        commands.Add(MigrationCommand.CreateTextsCheck($"The indexes and the triggers of {after.Name} are there", after.Name, after.Indexes, after.Triggers));

        var columns = deleted.Select(difference => difference.ComparedObject).OfType<IColumn>().ToList();
        var lostIndexes = before.Indexes.Except(after.Indexes).Select(index => index.Name).ToList();
        script.AddInactive($"Delete from {SqlText.Quote(table.Name)}: {string.Join(", ", deleted.Select(difference => $"{DifferenceText.GetDatabaseObjectType(difference).ToLowerInvariant()} {GetName(difference)}"))}"
            + $"{(lostIndexes.Count == 0 ? "" : $", with the indexes that use these columns: {SqlText.Join(lostIndexes)}")}. To delete only a part, choose only this part in the list of the differences", commands,
            columns.Any(column => !column.IsGenerated) ? new MigrationWarning($"All the values of these columns are lost: {SqlText.Join(columns.Where(column => !column.IsGenerated).Select(column => column.Name))}.", true) : null,
            GetUseWarning(columns.SelectMany(column => FindUsers([table.Name, column.Name]))));
    }

    private void Omit(IDatabaseObjectDifference difference, string reason) =>
        script.AddOmission($"Delete the {DifferenceText.GetDatabaseObjectType(difference).ToLowerInvariant()} {GetName(difference)} of {SqlText.Quote(difference.OwnerName ?? "")}: {reason}");

    // SQLite does not give the name of all the constraints. The comparison then describes their content.
    private static string GetName(IDatabaseObjectDifference difference) => difference.ComparedObject switch
    {
        IColumn or ICheckConstraint { Name: not null } => SqlText.Quote(difference.Name),
        IPrimaryKey key => $"({SqlText.Join(key.Columns.Select(column => column.Name))})",
        IForeignKey key => $"({SqlText.Join(key.ColumnPairs.Select(pair => pair.ReferencingColumn.Name))}) to {SqlText.Quote(key.ReferencedTable.Name)}",
        _ => DifferenceText.GetName(difference)
    };

    /// <returns>Why it cannot be deleted, or null.</returns>
    private string? Remove(TableDesign table, object part)
    {
        var before = table.Copy();
        switch (part)
        {
            case IPrimaryKey:
                table.PrimaryKey = null;
                break;
            case IForeignKey key:
                table.ForeignKeys.Remove(key);
                break;
            case IUniqueConstraint constraint:
                table.UniqueConstraints.Remove(constraint);
                break;
            case ICheckConstraint constraint:
                table.CheckConstraints.Remove(constraint);
                break;
            case IColumn column:
                if (RemoveColumn(table, column) is { } reason)
                    return reason;
                break;
        }

        var removed = plan.GetRemoved<IForeignKey>().Select(difference => difference.ComparedObject).ToHashSet();
        var removedTables = plan.GetRemoved<ITable>().Select(difference => difference.ComparedObject).ToHashSet();
        var keys = plan.Tables.Where(change => !removedTables.Contains(change.Present)).SelectMany(change => change.After.ForeignKeys).Where(key => !removed.Contains(key));
        return table.FindOptionProblem() ?? table.FindAutoIncrementProblem() ?? table.FindConflictProblem()
            ?? (MigrationPlan.FindBrokenForeignKeys(before, table, keys).Any() ? "A foreign key that stays needs it." : null);
    }

    private string? RemoveColumn(TableDesign table, IColumn column)
    {
        table.Columns.Remove(column);
        if (table.Columns.All(item => item.IsGenerated))
            return "A table needs at least one ordinary column.";

        var removedIndexes = plan.GetRemoved<IIndex>().Select(difference => difference.ComparedObject).ToHashSet();
        var indexes = table.Indexes.Where(index => index.Columns.Any(item => item.Column is { } used && SqlText.AreSame(used.Name, column.Name)) || SqlText.Uses(GetContent(index), column.Name)).ToList();
        var users = indexes.Where(index => !removedIndexes.Contains(index)).Select(index => $"index {SqlText.Quote(index.Name)}")
            .Concat(table.IsInKey(column) ? ["the primary key"] : [])
            .Concat(table.UniqueConstraints.Where(constraint => constraint.Columns.Any(item => SqlText.AreSame(item.Name, column.Name))).Select(_ => "a unique constraint"))
            .Concat(table.CheckConstraints.Where(constraint => SqlText.Uses(constraint.CheckClause, column.Name)).Select(_ => "a check constraint"))
            .Concat(table.ForeignKeys.Where(key => key.ColumnPairs.Any(pair => SqlText.AreSame(pair.ReferencingColumn.Name, column.Name))).Select(_ => "a foreign key"))
            .Concat(table.Columns.Where(item => SqlText.Uses(item.GenerationExpression, column.Name)).Select(item => $"column {SqlText.Quote(item.Name)}")).Distinct().ToList();
        table.Indexes = table.Indexes.Except(indexes).ToList();
        return users.Count == 0 ? null : $"Something that stays uses it: {string.Join(", ", users)}. Choose to delete it too.";
    }

    // The name of the index and the one of its table come before the first parenthesis.
    private static string? GetContent(IIndex index) => index.Definition is { } text && SqlWords.Read(text).FirstOrDefault(word => word.Text == "(") is { Text: not null } word ? text[word.Start..] : null;

    #endregion
}
