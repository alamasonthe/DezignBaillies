using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Structure;

namespace SqlServer.Migrations;

/// <summary>
/// Finds what the chosen differences change, and what must be removed for a moment because it prevents SQL Server from doing it.
/// </summary>
internal class MigrationPlan
{
    internal IDatabaseStructure Reference { get; set; }
    internal IDatabaseStructure Compared { get; set; }

    /// <summary>The chosen differences that both analyses could read.</summary>
    internal IList<IDatabaseObjectDifference> Differences { get; set; }

    /// <summary>The chosen differences that the script cannot handle, and why. Nothing is deleted for them.</summary>
    internal IList<(IDatabaseObjectDifference Difference, string Reason)> Refused { get; set; } = [];

    internal TableText Text { get; set; }

    /// <summary>Columns that cannot change: a foreign key links them to one that keeps its type, or they are in an index that the script cannot create again.</summary>
    internal ISet<object> BlockedColumns { get; set; } = CreateSet();

    /// <summary>Columns of the compared database that are altered, or deleted and created again.</summary>
    internal ISet<object> TouchedColumns { get; set; } = CreateSet();

    /// <summary>Keys, constraints and indexes to delete, then to create again.</summary>
    internal ISet<object> Rebuilt { get; set; } = CreateSet();

    /// <summary>Views and functions with SCHEMABINDING, to delete, then to create again.</summary>
    internal ISet<object> RebuiltModules { get; set; } = CreateSet();

    /// <summary>The existing tables with a different list of columns or with another type of column.</summary>
    internal ISet<object> ChangedTables { get; set; } = CreateSet();

    private IDictionary<object, object> Replacements { get; set; } = new Dictionary<object, object>(ReferenceEqualityComparer.Instance);

    internal MigrationPlan(IDatabaseMigration migration)
    {
        Reference = migration.Comparison.Reference;
        Compared = migration.Comparison.Compared;
        Differences = migration.Differences.Where(difference => difference.State != DifferenceEnum.NotComparable).ToList();
        Text = new TableText(new[] { Reference, Compared }.SelectMany(structure => structure.SpecificDatabaseObjects)
            .Where(item => item.SpecificDatabaseObjectType == SpecificDatabaseObjectTypeNames.Type).ToList());

        FindRefused();
        foreach (var difference in Differences.Where(difference => difference.State == DifferenceEnum.Different))
            Replacements.Add(difference.ComparedObject!, difference.ReferenceObject!);
        FindBlockedColumns();
        RefuseForeignKeys();
        FindTouchedColumns();
        FindRebuiltParts();
        FindRebuiltModules();
    }

    /// <summary>A plan without any change, to write the objects of this structure as they are.</summary>
    internal MigrationPlan(IDatabaseStructure structure)
    {
        Reference = Compared = structure;
        Differences = [];
        Text = new TableText(structure.SpecificDatabaseObjects.Where(item => item.SpecificDatabaseObjectType == SpecificDatabaseObjectTypeNames.Type).ToList());
    }

    private static HashSet<object> CreateSet() => new(ReferenceEqualityComparer.Instance);

    internal IEnumerable<ITable> ComparedTables => Compared.Tables;

    internal IEnumerable<IDependentObject> ComparedModules => GetModules(Compared);

    internal static IEnumerable<IDependentObject> GetModules(IDatabaseStructure structure) =>
        structure.Views.Concat<IDependentObject>(structure.Procedures).Concat(structure.Functions);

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

    #region Columns

    // SQL Server changes the history with its table.
    internal static bool IsHistory(ITable table, IDatabaseStructure structure) => SqlText.GetProperty(table, PropertyNames.CurrentTable) is not null
        || structure.Tables.Any(item => SqlText.GetProperty(item, PropertyNames.HistoryTable) == $"{table.SchemaName}.{table.Name}");

    internal ColumnChangeEnum GetChange(IColumn reference, IColumn compared, ITable table)
    {
        if (reference.IsGenerated != compared.IsGenerated || reference.IsAutoIncrement != compared.IsAutoIncrement || IsHistory(table, Compared))
            return ColumnChangeEnum.Impossible;

        if (reference.IsGenerated)
        {
            // The type of a calculation follows the columns that it uses.
            var isSame = reference.GenerationExpression == compared.GenerationExpression
                && SqlText.GetProperty(reference, PropertyNames.IsStored) == SqlText.GetProperty(compared, PropertyNames.IsStored);
            return reference.GenerationExpression is null || (!isSame && BlockedColumns.Contains(compared)) ? ColumnChangeEnum.Impossible : isSame ? ColumnChangeEnum.None : ColumnChangeEnum.Rebuild;
        }

        if (Text.GetTypeAndRule(reference) == Text.GetTypeAndRule(compared))
            return ColumnChangeEnum.None;
        return new[] { reference, compared }.Any(column => column.DataType is "timestamp" or "rowversion")
            || BlockedColumns.Contains(compared)
            ? ColumnChangeEnum.Impossible : ColumnChangeEnum.Alter;
    }

    // Both columns of a foreign key must have the same type. When one of them cannot change, the other one cannot either, and so on.
    private void FindBlockedColumns()
    {
        var pairs = ComparedTables.SelectMany(table => table.ForeignKeys.SelectMany(key => key.ColumnPairs.Select(pair => (Table: table, Key: key, pair.ReferencingColumn, pair.ReferencedColumn)))).ToList();
        // Such an index would be deleted, and the script could not create it again.
        foreach (var table in ComparedTables)
        {
            foreach (var index in table.Indexes.Where(index => !TableText.CanWrite(index)))
                BlockedColumns.UnionWith(table.Columns.Where(column => Uses(index, column, table.Columns)));
        }

        var isComplete = false;
        while (!isComplete)
        {
            var count = BlockedColumns.Count;
            foreach (var (table, key, source, referenced) in pairs)
            {
                var (sourceType, referencedType) = (GetFinalType(source, table), GetFinalType(referenced, key.ReferencedTable));
                if (sourceType == referencedType)
                    continue;
                if (sourceType != source.DataType)
                    BlockedColumns.Add(source);
                if (referencedType != referenced.DataType)
                    BlockedColumns.Add(referenced);
            }
            isComplete = BlockedColumns.Count == count;
        }
    }

    // A new foreign key can also link a column to one that keeps another type than in the reference.
    private void RefuseForeignKeys()
    {
        foreach (var difference in Differences.Where(difference => difference is { ReferenceObject: IForeignKey, ReferenceOwner: ITable }).ToList())
        {
            if (!HasOtherTypes((ITable)difference.ReferenceOwner!, (IForeignKey)difference.ReferenceObject!))
                continue;
            Refused.Add((difference, "The two columns that it links would not have the same type. Their changes must be chosen too, and be possible."));
            Differences.Remove(difference);
            if (difference.ComparedObject is { } compared)
                Replacements.Remove(compared);
        }
    }

    internal bool HasOtherTypes(ITable table, IForeignKey key) =>
        key.ColumnPairs.Any(pair => !SqlText.AreSame(GetFinalTypeByName(table, pair.ReferencingColumn), GetFinalTypeByName(key.ReferencedTable, pair.ReferencedColumn)));

    private string GetFinalTypeByName(ITable table, IColumn reference)
    {
        var found = ComparedTables.FirstOrDefault(item => SqlText.AreSame(item.SchemaName, table.SchemaName) && SqlText.AreSame(item.Name, table.Name));
        return found?.Columns.FirstOrDefault(column => SqlText.AreSame(column.Name, reference.Name)) is { } column ? GetFinalType(column, found) : reference.DataType;
    }

    private string GetFinalType(IColumn compared, ITable table) =>
        IsChosen(compared) && GetChange(GetFinal(compared), compared, table) != ColumnChangeEnum.Impossible ? GetFinal(compared).DataType : compared.DataType;

    internal IList<string> GetForeignKeyNames(IColumn compared) => ComparedTables.SelectMany(table => table.ForeignKeys)
        .Where(key => key.ColumnPairs.Any(pair => pair.ReferencingColumn == compared || pair.ReferencedColumn == compared)).Select(key => key.Name!).ToList();

    private void FindTouchedColumns()
    {
        foreach (var difference in Differences.Where(difference => difference is { ReferenceObject: IColumn or null, ComparedObject: IColumn or null, ComparedOwner: ITable }))
        {
            var table = (ITable)difference.ComparedOwner!;
            if (difference is { ReferenceObject: IColumn reference, ComparedObject: IColumn compared })
            {
                if (GetChange(reference, compared, table) is not (ColumnChangeEnum.Alter or ColumnChangeEnum.Rebuild))
                    continue;
                TouchedColumns.Add(compared);
            }
            else if (difference.State == DifferenceEnum.OnlyInCompared)
                continue;
            ChangedTables.Add(table);
        }

        // A computed column cannot use another one, so one pass is enough.
        foreach (var table in ComparedTables)
        {
            var touched = table.Columns.Where(TouchedColumns.Contains).ToList();
            foreach (var column in table.Columns.Where(column => column.IsGenerated && touched.Any(item => SqlText.Uses(column.GenerationExpression, item.Name))))
                TouchedColumns.Add(column);
        }
    }

    #endregion

    #region Keys, constraints and indexes

    private void FindRebuiltParts()
    {
        foreach (var table in ComparedTables)
        {
            var touched = table.Columns.Where(TouchedColumns.Contains).ToList();
            if (table.PrimaryKey is { } key && (key.Columns.Any(TouchedColumns.Contains) || HasOtherContent(key, item => TableText.GetKey(item))))
                Rebuilt.Add(key);
            foreach (var constraint in table.UniqueConstraints.Where(item => item.Columns.Any(TouchedColumns.Contains) || HasOtherContent(item, constraint => TableText.GetKey(constraint))))
                Rebuilt.Add(constraint);
            foreach (var constraint in table.CheckConstraints.Where(item => touched.Any(column => SqlText.Uses(item.CheckClause, column.Name)) || HasOtherContent(item, GetContent)))
                Rebuilt.Add(constraint);
            foreach (var index in table.Indexes.Where(index => IsChosen(index) || touched.Any(column => Uses(index, column, table.Columns))))
                Rebuilt.Add(index);
        }

        foreach (var index in Compared.Views.SelectMany(view => view.Indexes).Where(IsChosen))
            Rebuilt.Add(index);
        foreach (var key in ComparedTables.SelectMany(table => table.ForeignKeys))
        {
            if (HasOtherContent(key, GetContent) || key.ColumnPairs.Any(pair => TouchedColumns.Contains(pair.ReferencingColumn) || TouchedColumns.Contains(pair.ReferencedColumn))
                || UsesRebuiltKey(key))
                Rebuilt.Add(key);
        }
    }

    /// <summary>The name is not part of the content, because it can change alone.</summary>
    internal static string GetContent(IForeignKey key) => $"{TableText.GetForeignKey(key)} {TableText.IsEnabled(key)} {TableText.IsChecked(key)}";

    internal static string GetContent(ICheckConstraint constraint) => $"{TableText.GetCheck(constraint)} {TableText.IsEnabled(constraint)} {TableText.IsChecked(constraint)}";

    private bool HasOtherContent<T>(T compared, Func<T, string> getContent) where T : class => IsChosen(compared) && getContent(GetFinal(compared)) != getContent(compared);

    private static bool Uses(IIndex index, IColumn column, IList<IColumn> columns) => index.Columns.Any(item => item.Column == column) || SqlText.Uses(index.FilterCondition, column.Name)
        || SqlText.GetProperty(index, PropertyNames.IndexKind) == "Clustered columnstore"
        || TableText.GetIncludedColumns(index, columns) is not { } included || included.Contains(column);

    // A foreign key needs a primary key, a unique constraint or a unique index on the columns that it references.
    private bool UsesRebuiltKey(IForeignKey key)
    {
        var table = key.ReferencedTable;
        var columns = key.ColumnPairs.Select(pair => pair.ReferencedColumn).ToHashSet();
        return (table.PrimaryKey is { } primaryKey && Rebuilt.Contains(primaryKey) && columns.SetEquals(primaryKey.Columns))
            || table.UniqueConstraints.Any(item => Rebuilt.Contains(item) && columns.SetEquals(item.Columns))
            || table.Indexes.Any(item => item.IsUnique && Rebuilt.Contains(item) && columns.SetEquals(item.Columns.Select(part => part.Column).OfType<IColumn>()));
    }

    #endregion

    #region Views and functions

    internal static bool HasSchemaBinding(IDependentObject module) => module.Definition?.Contains("SCHEMABINDING", StringComparison.OrdinalIgnoreCase) == true;

    private void FindRebuiltModules()
    {
        var modules = ComparedModules.Where(module => module is not IProcedure && HasSchemaBinding(module)).ToList();
        var isComplete = false;
        while (!isComplete)
        {
            // Another object with SCHEMABINDING can use one that was just found.
            var found = modules.Where(module => !RebuiltModules.Contains(module) && module.Dependencies is { } used
                && (used.Tables.Any(table => table.Columns.Any(TouchedColumns.Contains))
                    || used.Views.Concat<IDependentObject>(used.Functions).Any(item => item != module && (IsChosen(item) || RebuiltModules.Contains(item))))).ToList();
            foreach (var module in found)
                RebuiltModules.Add(module);
            isComplete = found.Count == 0;
        }
    }

    #endregion

    #region What will exist after the script

    /// <summary>The columns of the same table in the reference.</summary>
    internal IList<IColumn> GetReferenceColumns(ITable table) => Reference.Tables
        .FirstOrDefault(item => item.SchemaName == table.SchemaName && item.Name == table.Name)?.Columns ?? [];

    // Without one difference, another one can become impossible too.
    private void FindRefused()
    {
        var isComplete = false;
        while (!isComplete)
        {
            var found = Differences.Select(difference => (Difference: difference, Reason: GetObstacle(difference))).Where(item => item.Reason is not null).ToList();
            foreach (var (difference, reason) in found)
                Refused.Add((difference, reason!));
            Differences = Differences.Except(found.Select(item => item.Difference)).ToList();
            isComplete = found.Count == 0;
        }
    }

    private string? GetObstacle(IDatabaseObjectDifference difference)
    {
        if (difference.ReferenceObject is null)
            return null;
        if (difference.ReferenceObject is IIndex index && new[] { index, difference.ComparedObject }.OfType<IIndex>().Any(item => !TableText.CanWrite(item)))
            return "The script does not handle this kind of index.";
        if (difference.ReferenceObject is ICheckConstraint { CheckClause: null })
            return "Its condition was not read.";

        var missing = GetMissingObjects(difference);
        return missing.Count == 0 ? null : $"It needs what is missing and was not chosen: {string.Join(", ", missing)}.";
    }

    private IList<string> GetMissingObjects(IDatabaseObjectDifference difference) => (difference.ReferenceObject, difference.ReferenceOwner) switch
    {
        (ITable table, _) when difference.State == DifferenceEnum.OnlyInReference => GetMissingObjects(table.Columns, table.CheckConstraints.Select(constraint => constraint.CheckClause)),
        (IColumn column, ITable table) => [.. GetMissingObjects([column], []), .. GetMissingColumns(table, GetUsedColumns(column.GenerationExpression, table.Columns))],
        (ICheckConstraint constraint, ITable table) => [.. GetMissingObjects([], [constraint.CheckClause]), .. GetMissingColumns(table, GetUsedColumns(constraint.CheckClause, table.Columns))],
        (IPrimaryKey key, ITable table) => GetMissingColumns(table, key.Columns),
        (IUniqueConstraint constraint, ITable table) => GetMissingColumns(table, constraint.Columns),
        (IForeignKey key, ITable table) => GetMissingColumns(table, key),
        (IIndex index, ITable table) => GetMissingColumns(table, table.Columns.Where(column => Uses(index, column, table.Columns))),
        (IIndex index, IView view) => GetMissingColumns((IView)difference.ComparedOwner!, view.Columns.Where(column => Uses(index, column, view.Columns))),
        (IView or IFunction, _) => GetMissingObjects((IDependentObject)difference.ReferenceObject),
        _ => []
    };

    // The types, the functions and the sequences that a table uses.
    private IList<string> GetMissingObjects(IList<IColumn> columns, IEnumerable<string?> conditions)
    {
        var expressions = columns.SelectMany(column => new[] { column.ColumnDefault, column.GenerationExpression }).Concat(conditions).ToList();
        var types = GetNames(Reference, SpecificDatabaseObjectTypeNames.Type).Where(name => columns.Any(column => Text.GetDataType(column) == name));
        return types.Concat(GetNames(Reference, SpecificDatabaseObjectTypeNames.Sequence).Concat(GetFunctionNames(Reference)).Where(name => expressions.Any(expression => expression?.Contains(name, StringComparison.OrdinalIgnoreCase) == true)))
            .Except(GetNames(Compared, SpecificDatabaseObjectTypeNames.Type).Concat(GetNames(Compared, SpecificDatabaseObjectTypeNames.Sequence)).Concat(GetFunctionNames(Compared)), StringComparer.OrdinalIgnoreCase)
            .Except(Differences.Where(item => item is { State: DifferenceEnum.OnlyInReference, ReferenceObject: ISpecificDatabaseObject or IFunction }).Select(item => SqlText.GetName(item.SchemaName, item.Name)))
            .ToList();
    }

    private static IEnumerable<string> GetFunctionNames(IDatabaseStructure structure) => GetModules(structure).OfType<IFunction>().Select(function => SqlText.GetName(function.SchemaName, function.Name));

    private static IEnumerable<string> GetNames(IDatabaseStructure structure, string type) =>
        structure.SpecificDatabaseObjects.Where(item => item.SpecificDatabaseObjectType == type).Select(item => SqlText.GetName(item.SchemaName, item.Name));

    private IList<string> GetMissingObjects(IDependentObject module) => module.Dependencies is not { } used ? []
        : used.Tables.Where(table => FindTable(table) is null).Select(SqlText.GetName)
            .Concat(used.Views.Concat<IDependentObject>(used.Functions).Where(item => item != module && !WillExist(item)).Select(item => SqlText.GetName(item.SchemaName, item.Name)))
            .Concat(used.ColumnUsages.Where(item => item.Value is not null && FindTable(item.Key) is not null).SelectMany(item => GetMissingColumns(item.Key, item.Value!)))
            .Concat(used.Functions.Where(function => function != module && KeepsOtherResult(function)).Select(function => $"the new result of {SqlText.GetName(function.SchemaName, function.Name)}")).ToList();

    // The present function returns for example a value, and the one of the reference a table.
    private bool KeepsOtherResult(IFunction reference)
    {
        var present = ComparedModules.OfType<IFunction>().FirstOrDefault(item => SqlText.AreSame(item.SchemaName, reference.SchemaName) && SqlText.AreSame(item.Name, reference.Name));
        return present?.Definition is { } oldText && reference.Definition is { } newText && oldText != newText
            && !Differences.Any(difference => difference.ComparedObject == present) && new ModuleText(oldText).ReturnKind != new ModuleText(newText).ReturnKind;
    }

    private static IEnumerable<IColumn> GetUsedColumns(string? expression, IList<IColumn> columns) => columns.Where(column => SqlText.Uses(expression, column.Name));

    internal IList<string> GetMissingColumns(ITable table, IForeignKey key) =>
        [.. GetMissingColumns(table, key.ColumnPairs.Select(pair => pair.ReferencingColumn)), .. GetMissingColumns(key.ReferencedTable, key.ColumnPairs.Select(pair => pair.ReferencedColumn))];

    private IList<string> GetMissingColumns(ITable table, IEnumerable<IColumn> columns)
    {
        if (FindTable(table) is not { } found)
            return [SqlText.GetName(table)];

        var existing = found.Columns.Concat(GetNew<IColumn>(found)).Select(column => column.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return columns.Where(column => !existing.Contains(column.Name)).Select(column => $"{SqlText.GetName(table)}.{SqlText.Quote(column.Name)}").ToList();
    }

    private IList<string> GetMissingColumns(IView compared, IEnumerable<IColumn> columns)
    {
        var final = Differences.FirstOrDefault(difference => difference.ComparedObject == compared && difference.ReferenceObject is not null)?.ReferenceObject as IView ?? compared;
        return columns.Where(column => !final.Columns.Any(item => SqlText.AreSame(item.Name, column.Name)))
            .Select(column => $"{SqlText.GetName(compared.SchemaName, compared.Name)}.{SqlText.Quote(column.Name)}").ToList();
    }

    /// <summary>The table with this name in the compared database, or among the new ones that the user chose.</summary>
    private ITable? FindTable(ITable table) => ComparedTables.Concat(GetNew<ITable>())
        .FirstOrDefault(item => SqlText.AreSame(item.SchemaName, table.SchemaName) && SqlText.AreSame(item.Name, table.Name));

    private bool WillExist(IDependentObject module) => ComparedModules.Concat(GetNew<IDependentObject>())
        .Any(item => SqlText.AreSame(item.SchemaName, module.SchemaName) && SqlText.AreSame(item.Name, module.Name));

    #endregion
}
