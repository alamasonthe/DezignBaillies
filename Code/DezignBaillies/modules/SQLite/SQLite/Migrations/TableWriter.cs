using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Structure;

namespace SQLite.Migrations;

/// <summary>Writes the new tables and the changes of the present ones.</summary>
internal class TableWriter(MigrationPlan plan, MigrationScript script)
{
    #region New tables

    internal void CreateTables()
    {
        foreach (var table in plan.GetNew<ITable>().Where(MigrationPlan.IsVirtual))
            script.Add($"Virtual table {SqlText.Quote(table.Name)}, without rows",
                [new(TableCreationWriter.GetVirtualCreation(table)),
                    MigrationCommand.CreateExistenceCheck($"The virtual table {table.Name} exists", "table", table.Name, true)]);

        foreach (var table in plan.NewTables)
        {
            var name = SqlText.Quote(table.Name);
            script.Add($"Table {name}", [new(table.GetCreation(table.Name)), CreateColumnsCheck(table)]);
            foreach (var (_, key, reason) in plan.LeftForeignKeys.Where(item => item.Table == table))
                script.AddOmission($"Foreign key of {name} to {SqlText.Quote(key.ReferencedTable.Name)}: {reason}");
            if (table.FindConflictProblem() is { } problem)
                script.AddOmission($"Table {name} is created without some of its rules ON CONFLICT. {problem}");
        }
    }

    private static MigrationCommand CreateColumnsCheck(TableDesign table) => table.CreateColumnsCheck($"The columns of {table.Name} are the expected ones");

    #endregion

    #region Existing tables

    /// <summary>A table that is created again would lose what was added after its analysis.</summary>
    internal void CheckAnalysis()
    {
        foreach (var change in plan.Tables.Where(change => change.IsRebuilt))
        {
            script.AddAnalysisCheck(change.Before.CreateColumnsCheck($"The columns of {change.Before.Name} are still the ones of the saved structure"));
            script.AddAnalysisCheck(change.Before.CreatePartsCheck($"The keys of {change.Before.Name} are still the ones of the saved structure"));
            script.AddAnalysisCheck(MigrationCommand.CreateTextsCheck($"The indexes and the triggers of {change.Before.Name} are still the ones of the saved structure",
                change.Before.Name, change.Before.Indexes, change.Before.Triggers));
        }
    }

    internal void ProposeRenamings()
    {
        foreach (var change in plan.Tables)
        {
            var removed = plan.GetRemoved<IColumn>().Where(difference => difference.ComparedOwner == change.Present).Select(difference => (IColumn)difference.ComparedObject!).ToList();
            foreach (var column in plan.GetNew<IColumn>(change.Present).Where(column => !column.IsGenerated))
            {
                foreach (var old in removed.Where(old => !old.IsGenerated && SqlText.AreSame(old.DataType, column.DataType)))
                    script.AddInactive($"Perhaps the column {SqlText.Quote(old.Name)} of {SqlText.Quote(change.Present.Name)} was only renamed to {SqlText.Quote(column.Name)}. "
                        + "Then run this command alone, read the structure of the database again, and write a new script.",
                        [new($"ALTER TABLE {SqlText.Quote(change.Present.Name)} RENAME COLUMN {SqlText.Quote(old.Name)} TO {SqlText.Quote(column.Name)};")]);
            }
        }
    }

    internal void ChangeTables()
    {
        foreach (var change in plan.Tables)
        {
            if (change.IsRebuilt)
                script.AddWithDetails($"Table {SqlText.Quote(change.After.Name)}, created again with its rows, because ALTER TABLE is not enough", GetReasons(change).ToList(),
                    GetRebuild(change.Before, change.After), GetWarnings(change));
            else if (change.AddedColumns.Count > 0)
                AddColumns(change);
        }
    }

    private void AddColumns(TableChange change)
    {
        var name = SqlText.Quote(change.After.Name);
        var model = MigrationPlan.GetTables(plan.Reference).First(table => table.Name == change.After.Name).Columns;
        foreach (var (column, key) in change.AddedColumns)
        {
            var isMoved = model.Skip(model.IndexOf(column) + 1).Any(next => change.Before.FindColumn(next.Name) is not null);
            script.Add($"New column {SqlText.Quote(column.Name)} of {name}{(isMoved ? ". SQLite adds it at the end, so the order of the columns is not the one of the model" : "")}",
                [new($"ALTER TABLE {name} ADD COLUMN {TableDesign.GetDefinition(column, "", false)}{(key is null ? "" : $" {TableDesign.GetReference(key)}")};")]);
        }
        script.Add($"The columns of {name} must now be these ones", [CreateColumnsCheck(change.After)]);
    }

    /// <summary>
    /// The way that SQLite recommends. The present table keeps its name until its rows are copied, so the views, the triggers and the foreign keys
    /// of the other tables always find it. Its indexes and its triggers disappear with it.
    /// </summary>
    internal IList<MigrationCommand> GetRebuild(TableDesign before, TableDesign after)
    {
        var temporaryName = GetTemporaryName(after.Name);
        var (name, other) = (SqlText.Quote(after.Name), SqlText.Quote(temporaryName));
        var commands = new List<MigrationCommand>
        {
            new(after.GetCreation(temporaryName)),
            new(GetCopy(before, after, other, name)),
            MigrationCommand.CreateCheck($"All the rows of {after.Name} are copied", $"(SELECT count(*) FROM {other})", $"(SELECT count(*) FROM {name})")
        };

        // The next number stays the same, even when the last rows were deleted.
        if (new[] { before, after }.All(table => table.Columns.Any(column => column.IsAutoIncrement)))
        {
            commands.Add(new($"DELETE FROM sqlite_sequence WHERE name = {SqlText.GetText(temporaryName)};"));
            commands.Add(new($"INSERT INTO sqlite_sequence (name, seq) SELECT {SqlText.GetText(temporaryName)}, seq FROM sqlite_sequence WHERE name = {SqlText.GetText(before.Name)};"));
            commands.Add(MigrationCommand.CreateCheck($"The next number of {after.Name} is kept",
                $"(SELECT seq FROM sqlite_sequence WHERE name = {SqlText.GetText(temporaryName)})", $"(SELECT seq FROM sqlite_sequence WHERE name = {SqlText.GetText(before.Name)})"));
        }

        commands.Add(new($"DROP TABLE {name};"));
        commands.Add(new($"ALTER TABLE {other} RENAME TO {name};"));
        commands.Add(MigrationCommand.CreateExistenceCheck($"The new table {after.Name} has its final name", "table", temporaryName, false));
        commands.Add(CreateColumnsCheck(after));
        return commands;
    }

    private string GetTemporaryName(string name)
    {
        var used = plan.GetFinalNames().Concat(MigrationPlan.GetTables(plan.Compared).Concat(MigrationPlan.GetTables(plan.Reference)).SelectMany(table => table.Indexes).Select(index => index.Name)).ToList();
        var result = $"{name}_migration";
        for (var number = 2; used.Any(item => SqlText.AreSame(item, result)); number++)
            result = $"{name}_migration{number}";
        return result;
    }

    private static string GetCopy(TableDesign before, TableDesign after, string target, string source)
    {
        // OR ABORT prevents a rule ON CONFLICT from ignoring or replacing a row.
        var columns = new List<(string Name, string Value)>();

        // Other objects, for example a search index, can keep the number of a row.
        if (!after.HasRowIdKey && !after.IsWithoutRowId && !before.IsWithoutRowId && after.GetRowIdName() is { } targetId && before.GetRowIdName() is { } sourceId)
            columns.Add((targetId, sourceId));
        foreach (var column in after.Columns.Where(column => !column.IsGenerated))
        {
            if (before.FindColumn(column.Name) is { } present)
                columns.Add((SqlText.Quote(column.Name), SqlText.Quote(present.Name)));
            else if (IsValueMissing(after, column))
                columns.Add((SqlText.Quote(column.Name), $"NULL /* your value for {SqlText.Quote(column.Name).Replace("*/", "* /")} */"));
        }
        return $"""
            INSERT OR ABORT INTO {target} ({string.Join(", ", columns.Select(column => column.Name))})
                SELECT {string.Join(", ", columns.Select(column => column.Value))} FROM {source};
            """;
    }

    private static bool IsValueMissing(TableDesign after, IColumn column) =>
        column is { IsNullable: false, IsGenerated: false, ColumnDefault: null } && !(after.HasRowIdKey && after.IsInKey(column));

    #endregion

    #region Explanations

    private IEnumerable<string> GetReasons(TableChange change)
    {
        var (before, after) = (change.Before, change.After);
        if (plan.IsChosen(change.Present))
            {
            var difference = plan.Differences.Single(difference => difference.ComparedObject == change.Present);
            foreach (var (name, wanted, present) in difference.Properties.Where(property => property.State == PropertyStateEnum.Different).Select(property => DifferenceText.GetTableProperty(property, difference)))
                yield return $"{name}: {present ?? "none"}, becomes {wanted ?? "none"}";
        }
        foreach (var (reference, compared) in plan.GetChanged<IColumn>().Where(item => change.Present.Columns.Contains(item.Compared)))
            yield return $"Column {SqlText.Quote(compared.Name)}, {Describe(compared)}, becomes {Describe(reference)}";
        foreach (var column in after.Columns.Where(column => before.FindColumn(column.Name) is null))
            yield return $"New column {SqlText.Quote(column.Name)}, {Describe(column)}";
        if (before.PrimaryKey != after.PrimaryKey)
            yield return "Other primary key";
        if (!before.UniqueConstraints.SequenceEqual(after.UniqueConstraints))
            yield return "Other unique constraints";
        if (!before.CheckConstraints.SequenceEqual(after.CheckConstraints))
            yield return "Other check constraints";
        if (!before.ForeignKeys.SequenceEqual(after.ForeignKeys))
            yield return "Other foreign keys";
    }

    private static string Describe(IColumn column) => string.Join(' ', new[]
    {
        column.DataType.Length == 0 ? "no type" : column.DataType,
        column.IsNullable ? "accepting NULL" : "required",
        column.ColumnDefault is { } value ? $"default {value}" : null,
        column.IsAutoIncrement ? "auto-incremented" : null,
        column.IsGenerated ? $"computed as {column.GenerationExpression}{(SqlText.GetProperty(column, PropertyNames.IsStored) == "Yes" ? " and stored" : "")}" : null,
        SqlText.GetProperty(column, PropertyNames.OnConflict) is { } rule ? $"ON CONFLICT {rule}" : null,
        SqlText.GetProperty(column, PropertyNames.Collation) is { } collation ? $"collation {collation}" : null
    }.OfType<string>());

    private IList<MigrationWarning?> GetWarnings(TableChange change)
    {
        var warnings = new List<MigrationWarning?>();
        var (before, after) = (change.Before, change.After);
        foreach (var column in after.Columns.Where(column => !column.IsGenerated))
        {
            var name = SqlText.Quote(column.Name);
            if (before.FindColumn(column.Name) is not { } present)
            {
                if (IsValueMissing(after, column))
                    warnings.Add(new($"The new column {name} is required and has no default. If the table contains rows, replace NULL with your value in the command that copies them. Otherwise nothing is changed."));
                continue;
            }

            if (!ColumnAffinity.KeepsValues(present.DataType, column.DataType))
                warnings.Add(new($"The type of {name} changes from {present.DataType} to {column.DataType}. SQLite can convert its values, for example the text 007 into the number 7.", true));
            if (present.IsNullable && !column.IsNullable && !(before.HasRowIdKey && before.IsInKey(column)))
                warnings.Add(new($"The column {name} becomes required. If a row contains NULL, nothing is changed. Before, fill these rows with your own value: "
                    + $"UPDATE {SqlText.Quote(after.Name)} SET {name} = <your value> WHERE {name} IS NULL;"));
            if (present.IsGenerated)
                warnings.Add(new($"The column {name} is no longer computed. It keeps the present results as ordinary values."));
        }

        if (before.PrimaryKey != after.PrimaryKey || after.UniqueConstraints.Except(before.UniqueConstraints).Any())
            warnings.Add(new("If two rows have the same values in a new key or in a new unique constraint, nothing is changed."));
        if (after.CheckConstraints.Except(before.CheckConstraints).Any())
            warnings.Add(new("If a row does not meet a new condition, nothing is changed."));
        if (after.ForeignKeys.Except(before.ForeignKeys).Any())
            warnings.Add(new("If a row has a new foreign key that references nothing, nothing is changed."));
        if (after.IsStrict && !before.IsStrict)
            warnings.Add(new("The table becomes STRICT. If a value does not have the type of its column, nothing is changed."));
        return warnings;
    }

    #endregion
}
