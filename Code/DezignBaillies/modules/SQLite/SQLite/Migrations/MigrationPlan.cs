using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Structure;

namespace SQLite.Migrations;

/// <summary>
/// Decides what the script changes, before anything is written. A chosen difference that cannot work is refused with its reason, and what depends on it is
/// examined again. Nothing is removed here: an object that only the compared database has stays in its table.
/// </summary>
internal class MigrationPlan
{
    internal IDatabaseStructure Reference { get; set; }
    internal IDatabaseStructure Compared { get; set; }

    /// <summary>The chosen differences that the script can write.</summary>
    internal IList<IDatabaseObjectDifference> Differences { get; set; }

    internal IList<(IDatabaseObjectDifference Difference, string Reason)> Refused { get; set; } = [];

    /// <summary>All the tables of the compared database, even the ones that stay the same.</summary>
    internal IList<TableChange> Tables { get; set; } = [];

    internal IList<TableDesign> NewTables { get; set; } = [];

    /// <summary>The foreign keys that a new table cannot have yet.</summary>
    internal IList<(TableDesign Table, IForeignKey Key, string Reason)> LeftForeignKeys { get; set; } = [];

    private IDictionary<object, object> Replacements { get; set; } = new Dictionary<object, object>(ReferenceEqualityComparer.Instance);

    internal MigrationPlan(IDatabaseMigration migration)
    {
        Reference = migration.Comparison.Reference;
        Compared = migration.Comparison.Compared;
        Differences = migration.Differences.Where(difference => difference.State != DifferenceEnum.NotComparable).ToList();

        // Without one difference, another one can become impossible too.
        var isComplete = false;
        while (!isComplete)
        {
            Design();
            var found = Differences.Select(difference => (Difference: difference, Reason: GetObstacle(difference))).Where(item => item.Reason is not null).ToList();
            foreach (var (difference, reason) in found)
                Refused.Add((difference, reason!));
            Differences = Differences.Except(found.Select(item => item.Difference)).ToList();
            isComplete = found.Count == 0;
        }
    }

    #region Objects

    internal static IEnumerable<ITable> GetTables(IDatabaseStructure structure) => structure.Tables;

    internal static IEnumerable<IView> GetViews(IDatabaseStructure structure) => structure.Views;

    internal static bool IsVirtual(ITable table) => SqlText.GetProperty(table, PropertyNames.VirtualTable) is not null;

    /// <summary>The object as it must be at the end: the one of the reference when the user chose it, otherwise the present one.</summary>
    internal T GetFinal<T>(T compared) where T : class => Replacements.TryGetValue(compared, out var reference) ? (T)reference : compared;

    internal bool IsChosen(object compared) => Replacements.ContainsKey(compared);

    /// <summary>The chosen objects that the compared database does not have.</summary>
    /// <param name="owner">Only the ones of this table or view of the compared database. All of them when it is null.</param>
    internal IEnumerable<T> GetNew<T>(object? owner = null) => Differences
        .Where(difference => difference.State == DifferenceEnum.OnlyInReference && (owner is null || difference.ComparedOwner == owner))
        .Select(difference => difference.ReferenceObject).OfType<T>();

    internal IEnumerable<IDatabaseObjectDifference> GetRemoved<T>() => Differences.Where(difference => difference.State == DifferenceEnum.OnlyInCompared && difference.ComparedObject is T);

    internal IEnumerable<(T Reference, T Compared)> GetChanged<T>() => Differences
        .Where(difference => difference.State == DifferenceEnum.Different && difference.ComparedObject is T)
        .Select(difference => ((T)difference.ReferenceObject!, (T)difference.ComparedObject!));

    /// <summary>The ordinary table with this name at the end of the script, or null.</summary>
    internal TableDesign? FindTable(string name) => Tables.Select(change => change.After).Concat(NewTables).FirstOrDefault(table => SqlText.AreSame(table.Name, name));

    /// <summary>The views and the tables at the end of the script.</summary>
    internal IEnumerable<string> GetFinalNames() => GetTables(Compared).Concat(GetNew<ITable>()).Select(table => table.Name)
        .Concat(GetViews(Compared).Concat(GetNew<IView>()).Select(view => view.Name));

    #endregion

    #region Tables

    private void Design()
    {
        Replacements.Clear();
        foreach (var difference in Differences.Where(difference => difference.State == DifferenceEnum.Different))
            Replacements.Add(difference.ComparedObject!, difference.ReferenceObject!);
        NewTables = GetNew<ITable>().Where(table => !IsVirtual(table)).Select(table => new TableDesign(table)).ToList();
        Tables = GetTables(Compared).Where(table => !IsVirtual(table)).Select(Design).ToList();

        LeftForeignKeys = NewTables.SelectMany(table => table.ForeignKeys.Select(key => (Table: table, Key: key, Reason: GetForeignKeyObstacle(key))))
            .Where(item => item.Reason is not null).Select(item => (item.Table, item.Key, item.Reason!)).ToList();
        foreach (var (table, key, _) in LeftForeignKeys)
            table.ForeignKeys.Remove(key);
    }

    private TableChange Design(ITable table)
    {
        var after = new TableDesign(table)
        {
            Columns = GetColumns(table),
            PrimaryKey = table.PrimaryKey is { } key ? GetFinal(key) : GetNew<IPrimaryKey>(table).FirstOrDefault(),
            ForeignKeys = GetParts(table, table.ForeignKeys),
            UniqueConstraints = GetParts(table, table.UniqueConstraints),
            CheckConstraints = GetParts(table, table.CheckConstraints),
            Indexes = GetParts(table, table.Indexes),
            Triggers = GetParts(table, table.Triggers)
        };
        after.SetOptions(GetFinal(table));
        after.IsKeyDescending = after.PrimaryKey?.Columns is [var keyColumn] && FindOwner(after.FindColumn(keyColumn.Name)) is { } owner && TableDesign.HasDescendingKey(owner);

        var change = new TableChange(table, after);
        var columns = GetNew<IColumn>(table).ToList();
        change.AddedColumns = columns.Where(CanAdd).Select(column => (column, GetOwnForeignKey(table, column))).ToList();
        var addedKeys = change.AddedColumns.Select(item => item.Key).OfType<IForeignKey>().ToList();
        change.IsRebuilt = change.AddedColumns.Count < columns.Count || IsChosen(table)
            || Differences.Any(difference => difference.ComparedOwner == table && NeedsAnotherTable(difference) && !addedKeys.Contains(difference.ReferenceObject));
        if (!change.IsRebuilt)
            after.Columns = [.. after.Columns.Except(columns), .. columns];
        return change;
    }

    private ITable? FindOwner(IColumn? column) => column is null ? null : GetTables(Compared).Concat(GetTables(Reference)).FirstOrDefault(table => table.Columns.Contains(column));

    private IList<T> GetParts<T>(ITable table, IList<T> present) where T : class => present.Select(GetFinal).Concat(GetNew<T>(table)).ToList();

    // The new columns take their place among the others. The present ones move only when the user chose their order.
    private IList<IColumn> GetColumns(ITable table)
    {
        var present = table.Columns.Select(GetFinal).ToList();
        var added = GetNew<IColumn>(table).ToList();
        var model = GetTables(Reference).FirstOrDefault(item => item.Name == table.Name)?.Columns ?? [];
        var common = present.Select(column => model.FirstOrDefault(item => item.Name == column.Name)).OfType<IColumn>().ToList();
        if (!IsChosen(table) && !common.SequenceEqual(model.Where(common.Contains)))
            return [.. present, .. added];

        var columns = model.Select(column => present.FirstOrDefault(item => item.Name == column.Name) ?? added.FirstOrDefault(item => item == column)).OfType<IColumn>().ToList();
        foreach (var (column, index) in present.Select((column, index) => (column, index)).Where(item => !columns.Contains(item.column)))
            columns.Insert(index == 0 ? 0 : columns.IndexOf(present[index - 1]) + 1, column);
        return columns;
    }

    private static bool NeedsAnotherTable(IDatabaseObjectDifference difference) =>
        (difference.State == DifferenceEnum.Different && difference.ComparedObject is IColumn)
        || (difference.State != DifferenceEnum.OnlyInCompared && difference.ReferenceObject is IPrimaryKey or IForeignKey or IUniqueConstraint or ICheckConstraint);

    // ALTER TABLE ADD accepts only a constant default, and no stored calculation. A required column needs a value for the present rows.
    private static bool CanAdd(IColumn column) => column.IsGenerated
        ? column.IsNullable && SqlText.GetProperty(column, PropertyNames.IsStored) != "Yes"
        : column.ColumnDefault is null ? column.IsNullable
        : IsConstant(column.ColumnDefault) && (column.IsNullable || !SqlText.AreSame(column.ColumnDefault, "NULL"));

    private static bool IsConstant(string value)
    {
        var text = value.TrimStart('+', '-', ' ');
        return SqlText.AreSame(text, "NULL") || (text.Length > 0 && char.IsAsciiDigit(text[0]) && text.All(character => char.IsAsciiLetterOrDigit(character) || character == '.'))
            || (value.StartsWith('\'') && SqlWords.Read(value).Count() == 1);
    }

    // ALTER TABLE can add a column with its own foreign key, when the present rows reference nothing.
    private IForeignKey? GetOwnForeignKey(ITable table, IColumn column) => column.IsGenerated || column.ColumnDefault is not null ? null
        : GetNew<IForeignKey>(table).FirstOrDefault(key => key.ColumnPairs.Count == 1 && key.ColumnPairs[0].ReferencingColumn == column);

    /// <summary>Why the analysis is not enough to create the present table again without losing something, or null.</summary>
    internal string? GetRebuildObstacle(ITable table)
    {
        var parts = new[] { StructureKindEnum.CheckConstraints, StructureKindEnum.ComputedColumns, StructureKindEnum.SpecificDatabaseObjectProperties, StructureKindEnum.Indexes, StructureKindEnum.Triggers };
        if (parts.Any(part => !Compared.Readings.TryGetValue(part, out var reading) || reading.State != ReadingStateEnum.Complete)
            || table.Columns.Any(column => column is { IsGenerated: true, GenerationExpression: null })
            || table.ForeignKeys.Any(key => SqlText.GetProperty(key, PropertyNames.IsDeferred) is null))
            return "The table must be created again, but its analysis did not read everything that it contains. Analyze the database again.";
        if (new TableDesign(table).FindConflictProblem() is { } problem)
            return problem;
        var expressions = table.CheckConstraints.Select(constraint => constraint.CheckClause).Concat(table.Columns.Select(column => column.GenerationExpression));
        return expressions.Any(text => SqlText.UsesAsOwner(text, table.Name))
            ? "The table must be created again under another name for a moment, but one of its conditions or calculations contains its present name." : null;
    }

    #endregion

    #region Obstacles

    private string? GetObstacle(IDatabaseObjectDifference difference)
    {
        // The deletions are only comments, and they have their own rules.
        if (difference.ReferenceObject is not { } reference)
            return null;
        if (difference.ComparedOwner is ITable virtualOwner && IsVirtual(virtualOwner) && reference is not ITrigger)
            return "SQLite cannot change a virtual table. Create it again, then fill it.";

        return GetNameObstacle(difference) ?? (reference, difference.ComparedOwner) switch
        {
            (ITable table, _) => GetTableObstacle(table, difference.ComparedObject as ITable),
            (IView view, _) => view.Definition is null ? "Its SQL text was not read." : GetMissing(GetMissingObjects(view)),
            (ITrigger trigger, _) => GetTriggerObstacle(trigger),
            (IIndex index, ITable owner) => index.Definition is null ? "Its SQL text was not read."
                : GetMissing(GetMissingColumns(owner, GetUsedColumns(index.Definition, (ITable)difference.ReferenceOwner!)))
                    ?? (difference.ComparedObject is null ? null : GetKeyObstacle(FindChange(owner))),
            (_, ITable owner) => GetPartObstacle(difference, FindChange(owner)),
            _ => "The script does not handle this kind of object."
        };
    }

    private TableChange FindChange(ITable table) => Tables.Single(change => change.Present == table);

    private static string? GetMissing(IEnumerable<string> names) => names.Distinct().ToList() is { Count: > 0 } missing
        ? $"It needs what is missing and was not chosen: {string.Join(", ", missing)}." : null;

    // The tables, the views and the indexes share the same names. The comparison tells apart two names that SQLite confuses.
    private string? GetNameObstacle(IDatabaseObjectDifference difference)
    {
        if (difference.State != DifferenceEnum.OnlyInReference)
            return null;
        return GetNameObstacle(difference.Name, difference.ReferenceObject switch
        {
            ITable or IView or IIndex => GetIndexedNames(),
            ITrigger => GetTriggerNames(),
            IColumn => ((ITable)difference.ComparedOwner!).Columns.Select(column => column.Name),
            _ => []
        });
    }

    private static string? GetNameObstacle(string name, IEnumerable<string> usedNames) => usedNames.FirstOrDefault(item => SqlText.AreSame(item, name)) is { } found
        ? $"The name {SqlText.Quote(found)} is already used, and SQLite does not distinguish the capital letters. Rename or delete this object first." : null;

    private IEnumerable<string> GetIndexedNames() => GetViews(Compared).Select(view => view.Name)
        .Concat(GetTables(Compared).SelectMany(table => table.Indexes.Select(index => index.Name).Append(table.Name)));

    private IEnumerable<string> GetTriggerNames() => GetTables(Compared).SelectMany(table => table.Triggers)
        .Concat(GetViews(Compared).SelectMany(view => view.Triggers)).Select(trigger => trigger.Name);

    private string? GetTriggerObstacle(ITrigger trigger) => trigger.Definition is null ? "Its SQL text was not read." : GetMissing(GetNamedObjects(trigger.Definition));

    /// <summary>The indexes and the triggers of a new table or view are not differences of their own.</summary>
    internal string? GetNewPartObstacle(IIndex index) => index.Definition is null ? "Its SQL text was not read." : GetNameObstacle(index.Name, GetIndexedNames());

    internal string? GetNewPartObstacle(ITrigger trigger) => GetNameObstacle(trigger.Name, GetTriggerNames()) ?? GetTriggerObstacle(trigger);

    private string? GetTableObstacle(ITable reference, ITable? compared)
    {
        if (compared is null)
        {
            if (reference.Columns.Any(column => column is { IsGenerated: true, GenerationExpression: null }) || reference.CheckConstraints.Any(constraint => constraint.CheckClause is null))
                return "A calculation or a condition was not read.";
            return null;
        }
        if (IsVirtual(reference) || IsVirtual(compared))
            return "SQLite cannot change a virtual table. Create it again, then fill it.";
        return GetRebuildObstacle(compared) ?? FindChange(compared).After.FindConflictProblem() ?? FindChange(compared).After.FindOptionProblem() ?? FindChange(compared).After.FindAutoIncrementProblem();
    }

    private string? GetPartObstacle(IDatabaseObjectDifference difference, TableChange change)
    {
        var owner = (ITable)difference.ReferenceOwner!;
        var reason = difference.ReferenceObject switch
        {
            IColumn column => GetColumnObstacle(column, difference.ComparedObject as IColumn, owner, change),
            IPrimaryKey key => GetMissing(GetMissingColumns(change.Present, key.Columns)) ?? change.After.FindAutoIncrementProblem() ?? change.After.FindConflictProblem(),
            IUniqueConstraint constraint => GetMissing(GetMissingColumns(change.Present, constraint.Columns)),
            ICheckConstraint constraint => constraint.CheckClause is null ? "Its condition was not read."
                : GetMissing(GetMissingColumns(change.Present, GetUsedColumns(constraint.CheckClause, owner)))
                    ?? (SqlText.UsesAsOwner(constraint.CheckClause, owner.Name) ? "Its condition contains the name of the table, which must be created again under another name for a moment." : null),
            IForeignKey key => GetMissing(GetMissingColumns(change.Present, key.ColumnPairs.Select(pair => pair.ReferencingColumn))) ?? GetForeignKeyObstacle(key),
            _ => null
        };
        if (reason is not null || !change.IsRebuilt || (difference.ReferenceObject is IColumn added && change.AddedColumns.Any(item => item.Column == added)))
            return reason;

        return (difference.ReferenceObject is IPrimaryKey or IUniqueConstraint ? GetKeyObstacle(change) : null) ?? GetRebuildObstacle(change.Present);
    }

    private string? GetKeyObstacle(TableChange change) => FindBrokenForeignKeys(change.Before, change.After, Tables.SelectMany(other => other.After.ForeignKeys)).Any()
        ? "A foreign key needs the present key. Change this foreign key first." : null;

    private string? GetColumnObstacle(IColumn reference, IColumn? compared, ITable owner, TableChange change)
    {
        if (SqlText.GetProperty(reference, PropertyNames.OnConflict) is not null && change.After.FindConflictProblem() is { } conflict)
            return conflict;
        if (reference.IsGenerated)
        {
            if (reference.GenerationExpression is null)
                return "Its calculation was not read.";
            if (compared is { IsGenerated: false })
                return "It becomes a computed column. The present values would be lost, so the script does not replace it.";
            if (SqlText.UsesAsOwner(reference.GenerationExpression, owner.Name))
                return "Its calculation contains the name of the table, which must be created again under another name for a moment.";
            if (GetMissing(GetMissingColumns(change.Present, GetUsedColumns(reference.GenerationExpression, owner))) is { } missing)
                return missing;
        }
        if (reference.IsAutoIncrement && change.After.FindAutoIncrementProblem() is { } problem)
            return problem;
        return change.After.IsStrict && reference.DataType != compared?.DataType ? change.After.FindOptionProblem() : null;
    }

    /// <summary>The foreign keys that lose the key that they reference. SQLite would then refuse to change the rows of their tables.</summary>
    internal static IEnumerable<IForeignKey> FindBrokenForeignKeys(TableDesign before, TableDesign after, IEnumerable<IForeignKey> keys) => keys
        .Where(key => SqlText.AreSame(key.ReferencedTable.Name, before.Name) && before.HasKey(GetReferencedNames(key)) && !after.HasKey(GetReferencedNames(key)));

    internal static IEnumerable<string> GetReferencedNames(IForeignKey key) => key.ColumnPairs.Select(pair => pair.ReferencedColumn.Name);

    internal string? GetForeignKeyObstacle(IForeignKey key)
    {
        if (FindTable(key.ReferencedTable.Name) is not { } table)
            return GetMissing([SqlText.Quote(key.ReferencedTable.Name)]);
        var missing = GetReferencedNames(key).Where(name => table.FindColumn(name) is null).Select(name => $"{SqlText.Quote(table.Name)}.{SqlText.Quote(name)}");
        return GetMissing(missing) ?? (table.HasKey(GetReferencedNames(key)) ? null
            : $"The columns that it references in {SqlText.Quote(table.Name)} have no primary key and no unique rule. This rule must exist or be chosen too.");
    }

    private static IEnumerable<IColumn> GetUsedColumns(string text, ITable owner) => owner.Columns.Where(column => SqlText.Uses(text, column.Name));

    private IEnumerable<string> GetMissingColumns(ITable compared, IEnumerable<IColumn> columns) => GetMissingColumns(FindChange(compared).After, columns);

    private static IEnumerable<string> GetMissingColumns(TableDesign table, IEnumerable<IColumn> columns) =>
        columns.Where(column => table.FindColumn(column.Name) is null).Select(column => $"{SqlText.Quote(table.Name)}.{SqlText.Quote(column.Name)}");

    // SQLite tells which columns a view uses. It does not tell through which other views.
    private IEnumerable<string> GetMissingObjects(IView view)
    {
        if (view.Dependencies is not { } used)
            return GetNamedObjects(view.Definition!);

        var names = GetFinalNames().ToList();
        var views = GetViews(Reference).Where(item => item != view && SqlText.Uses(view.Definition, item.Name)).Select(item => item.Name);
        return used.Tables.Select(table => table.Name).Concat(views).Where(name => !names.Any(item => SqlText.AreSame(item, name))).Select(SqlText.Quote)
            .Concat(used.ColumnUsages.Where(item => item.Value is not null).SelectMany(item => FindTable(item.Key.Name) is { } table ? GetMissingColumns(table, item.Value!) : []));
    }

    // SQLite tells nothing about a trigger, so any word that is the name of something missing counts.
    private IEnumerable<string> GetNamedObjects(string text)
    {
        var names = GetFinalNames().ToList();
        var tables = GetTables(Reference).Where(table => SqlText.Uses(text, table.Name)).ToList();
        return tables.Select(table => table.Name).Concat(GetViews(Reference).Where(view => SqlText.Uses(text, view.Name)).Select(view => view.Name))
            .Where(name => !names.Any(item => SqlText.AreSame(item, name))).Select(SqlText.Quote)
            .Concat(tables.SelectMany(table => FindTable(table.Name) is { } found ? GetMissingColumns(found, GetUsedColumns(text, table)) : []));
    }

    #endregion
}
