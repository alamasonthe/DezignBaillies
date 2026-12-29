using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Databases;

namespace SqlServer.Migrations;

/// <summary>
/// Finds what the chosen differences change, and what must be removed for a moment because it prevents SQL Server from doing it.
/// </summary>
internal class MigrationPlan
{
    internal IDatabaseStructure Reference { get; set; }
    internal IDatabaseStructure Compared { get; set; }

    /// <summary>The chosen differences that both analyses could read.</summary>
    internal IList<IDifference> Differences { get; set; }

    /// <summary>The chosen differences that need something that is missing and that the user did not choose.</summary>
    internal IList<(IDifference Difference, IList<string> MissingNames)> Incomplete { get; set; } = [];

    internal TableText Text { get; set; }

    /// <summary>Columns of the compared database that are altered, or deleted and created again.</summary>
    internal ISet<object> TouchedColumns { get; set; } = CreateSet();

    /// <summary>Keys, constraints and indexes to delete, then to create again.</summary>
    internal ISet<object> Rebuilt { get; set; } = CreateSet();

    /// <summary>Views and functions with SCHEMABINDING, to delete, then to create again.</summary>
    internal ISet<object> RebuiltModules { get; set; } = CreateSet();

    /// <summary>The existing tables with a different list of columns or with another type of column.</summary>
    internal ISet<object> ChangedTables { get; set; } = CreateSet();

    private IDictionary<object, object> Replacements { get; set; } = new Dictionary<object, object>(ReferenceEqualityComparer.Instance);

    internal MigrationPlan(IMigration migration)
    {
        Reference = migration.Comparison.Reference;
        Compared = migration.Comparison.Compared;
        Differences = migration.Differences.Where(difference => difference.State != DifferenceEnum.NotComparable).ToList();
        Text = new TableText(new[] { Reference, Compared }.SelectMany(structure => structure.SpecificKinds)
            .Where(kind => kind.Name == KindNames.Type).SelectMany(kind => kind.Objects).ToList());

        Incomplete = Differences.Select(difference => (Difference: difference, MissingNames: GetMissingObjects(difference))).Where(item => item.MissingNames.Count > 0).ToList();
        Differences = Differences.Except(Incomplete.Select(item => item.Difference)).ToList();

        foreach (var difference in Differences.Where(difference => difference.State == DifferenceEnum.Different))
            Replacements.Add(difference.ComparedObject!, difference.ReferenceObject!);
        FindTouchedColumns();
        FindRebuiltParts();
        FindRebuiltModules();
    }

    private static HashSet<object> CreateSet() => new(ReferenceEqualityComparer.Instance);

    internal IEnumerable<ITable> ComparedTables => Compared.Schemas.SelectMany(schema => schema.Tables);

    internal IEnumerable<IDependentObject> ComparedModules => GetModules(Compared);

    internal static IEnumerable<IDependentObject> GetModules(IDatabaseStructure structure) =>
        structure.Schemas.SelectMany(schema => schema.Views.Concat<IDependentObject>(schema.StoredProcedures).Concat(schema.Functions));

    /// <summary>The object as it must be at the end: the one of the reference when the user chose it, otherwise the present one.</summary>
    internal T GetFinal<T>(T compared) where T : class => Replacements.TryGetValue(compared, out var reference) ? (T)reference : compared;

    internal bool IsChosen(object compared) => Replacements.ContainsKey(compared);

    /// <summary>The chosen objects that the compared database does not have.</summary>
    /// <param name="owner">Only the ones of this table or view of the compared database. All of them when it is null.</param>
    internal IEnumerable<T> GetNew<T>(object? owner = null) => Differences
        .Where(difference => difference.State == DifferenceEnum.OnlyInReference && (owner is null || difference.ComparedOwner == owner))
        .Select(difference => difference.ReferenceObject).OfType<T>();

    internal IEnumerable<IDifference> GetRemoved<T>() => Differences.Where(difference => difference.State == DifferenceEnum.OnlyInCompared && difference.ComparedObject is T);

    internal IEnumerable<(T Reference, T Compared)> GetChanged<T>() => Differences
        .Where(difference => difference.State == DifferenceEnum.Different && difference.ComparedObject is T)
        .Select(difference => ((T)difference.ReferenceObject!, (T)difference.ComparedObject!));

    #region Columns

    // SQL Server changes the history with its table.
    internal static bool IsHistory(ITable table, IDatabaseStructure structure) => table.CreatedFor is not null
        || structure.Schemas.SelectMany(schema => schema.Tables).Any(item => SqlText.GetProperty(item, PropertyNames.HistoryTable) == $"{table.SchemaName}.{table.Name}");

    internal ColumnChangeEnum GetChange(IColumn reference, IColumn compared, ITable table)
    {
        if (reference.IsComputed != compared.IsComputed || reference.IsAutoIncrement != compared.IsAutoIncrement || IsHistory(table, Compared))
            return ColumnChangeEnum.Impossible;

        if (reference.IsComputed)
        {
            // The type of a calculation follows the columns that it uses.
            var isSame = reference.ComputedExpression == compared.ComputedExpression
                && SqlText.GetProperty(reference, PropertyNames.IsStored) == SqlText.GetProperty(compared, PropertyNames.IsStored);
            return reference.ComputedExpression is null ? ColumnChangeEnum.Impossible : isSame ? ColumnChangeEnum.None : ColumnChangeEnum.Rebuild;
        }

        if (Text.GetTypeAndRule(reference) == Text.GetTypeAndRule(compared))
            return ColumnChangeEnum.None;
        return new[] { reference, compared }.Any(column => column.DataType is "timestamp" or "rowversion") || GetOtherTypeKeys(reference, compared).Count > 0
            ? ColumnChangeEnum.Impossible : ColumnChangeEnum.Alter;
    }

    /// <summary>The present foreign keys that would link the new type to another one. SQL Server refuses them.</summary>
    internal IList<string> GetOtherTypeKeys(IColumn reference, IColumn compared) => reference.DataType == compared.DataType ? []
        : ComparedTables.SelectMany(table => table.ForeignKeys).Where(key => key.ColumnPairs.Any(pair =>
            (pair.SourceColumn == compared && GetFinal(pair.ReferencedColumn).DataType != reference.DataType)
            || (pair.ReferencedColumn == compared && GetFinal(pair.SourceColumn).DataType != reference.DataType))).Select(key => key.Name).ToList();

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
            foreach (var column in table.Columns.Where(column => column.IsComputed && touched.Any(item => SqlText.Uses(column.ComputedExpression, item.Name))))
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
            if (table.PrimaryKey is { } key && (key.Columns.Any(TouchedColumns.Contains) || HasOtherContent(key, TableText.GetKey)))
                Rebuilt.Add(key);
            foreach (var constraint in table.UniqueConstraints.Where(item => item.Columns.Any(TouchedColumns.Contains) || HasOtherContent(item, TableText.GetKey)))
                Rebuilt.Add(constraint);
            foreach (var constraint in table.CheckConstraints.Where(item => touched.Any(column => SqlText.Uses(item.Expression, column.Name)) || HasOtherContent(item, GetContent)))
                Rebuilt.Add(constraint);
            foreach (var index in table.Indexes.Where(index => IsChosen(index) || touched.Any(column => Uses(index, column, table))))
                Rebuilt.Add(index);
        }

        foreach (var index in Compared.Schemas.SelectMany(schema => schema.Views).SelectMany(view => view.Indexes).Where(IsChosen))
            Rebuilt.Add(index);
        foreach (var key in ComparedTables.SelectMany(table => table.ForeignKeys))
        {
            if (HasOtherContent(key, GetContent) || key.ColumnPairs.Any(pair => TouchedColumns.Contains(pair.SourceColumn) || TouchedColumns.Contains(pair.ReferencedColumn))
                || UsesRebuiltKey(key))
                Rebuilt.Add(key);
        }
    }

    /// <summary>The name is not part of the content, because it can change alone.</summary>
    internal static string GetContent(IForeignKey key) => $"{TableText.GetForeignKey(key)} {TableText.IsEnabled(key)} {TableText.IsChecked(key)}";

    internal static string GetContent(ICheckConstraint constraint) => $"{TableText.GetCheck(constraint)} {TableText.IsEnabled(constraint)} {TableText.IsChecked(constraint)}";

    private bool HasOtherContent<T>(T compared, Func<T, string> getContent) where T : class => IsChosen(compared) && getContent(GetFinal(compared)) != getContent(compared);

    private static bool Uses(IIndex index, IColumn column, ITable table) => index.Columns.Any(item => item.Column == column) || SqlText.Uses(index.FilterExpression, column.Name)
        || SqlText.GetProperty(index, PropertyNames.IndexKind) == "Clustered columnstore"
        || TableText.GetIncludedColumns(index, table.Columns) is not { } included || included.Contains(column);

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
        var modules = ComparedModules.Where(module => module is not IStoredProcedure && HasSchemaBinding(module)).ToList();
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

    // A type, a function or a sequence that a table or a field uses.
    private IList<string> GetMissingObjects(IDifference difference)
    {
        IList<IColumn> columns = difference.ReferenceObject switch { ITable table when difference.State == DifferenceEnum.OnlyInReference => table.Columns, IColumn column => [column], _ => [] };
        IList<ICheckConstraint> constraints = difference.ReferenceObject switch { ITable table when difference.State == DifferenceEnum.OnlyInReference => table.CheckConstraints, ICheckConstraint constraint => [constraint], _ => [] };
        if (columns.Count == 0 && constraints.Count == 0)
            return [];

        var expressions = columns.SelectMany(column => new[] { column.DefaultExpression, column.ComputedExpression }).Concat(constraints.Select(constraint => constraint.Expression)).ToList();
        var types = GetNames(Reference, KindNames.Type).Where(name => columns.Any(column => Text.GetDataType(column) == name));
        return types.Concat(GetNames(Reference, KindNames.Sequence).Concat(GetFunctionNames(Reference)).Where(name => expressions.Any(expression => expression?.Contains(name, StringComparison.OrdinalIgnoreCase) == true)))
            .Except(GetNames(Compared, KindNames.Type).Concat(GetNames(Compared, KindNames.Sequence)).Concat(GetFunctionNames(Compared)), StringComparer.OrdinalIgnoreCase)
            .Except(Differences.Where(item => item is { State: DifferenceEnum.OnlyInReference, ReferenceObject: ISpecificObject or IFunction }).Select(item => SqlText.GetName(item.SchemaName, item.Name)))
            .ToList();
    }

    private static IEnumerable<string> GetFunctionNames(IDatabaseStructure structure) => GetModules(structure).OfType<IFunction>().Select(function => SqlText.GetName(function.SchemaName, function.Name));

    private static IEnumerable<string> GetNames(IDatabaseStructure structure, string kind) =>
        structure.SpecificKinds.Where(item => item.Name == kind).SelectMany(item => item.Objects).Select(item => SqlText.GetName(item.SchemaName, item.Name));

    internal ITable? FindComparedTable(string schemaName, string name) =>
        ComparedTables.FirstOrDefault(table => SqlText.AreSame(table.SchemaName, schemaName) && SqlText.AreSame(table.Name, name));

    /// <summary>The columns of the same table in the reference.</summary>
    internal IList<IColumn> GetReferenceColumns(ITable table) => Reference.Schemas.SelectMany(schema => schema.Tables)
        .FirstOrDefault(item => item.SchemaName == table.SchemaName && item.Name == table.Name)?.Columns ?? [];

    /// <summary>The names among these ones that the table will not have, because the user did not choose them.</summary>
    internal IList<string> GetMissingColumns(ITable table, IEnumerable<string> names)
    {
        var existing = FindComparedTable(table.SchemaName, table.Name);
        var columns = existing is not null ? existing.Columns.Concat(GetNew<IColumn>(existing))
            : GetNew<ITable>().FirstOrDefault(item => SqlText.AreSame(item.SchemaName, table.SchemaName) && SqlText.AreSame(item.Name, table.Name))?.Columns ?? [];
        return names.Where(name => !columns.Any(column => SqlText.AreSame(column.Name, name))).Distinct().ToList();
    }

    internal bool WillExist(ITable table) => FindComparedTable(table.SchemaName, table.Name) is not null
        || GetNew<ITable>().Any(item => SqlText.AreSame(item.SchemaName, table.SchemaName) && SqlText.AreSame(item.Name, table.Name));

    internal bool WillExist(IDependentObject module) => ComparedModules.Concat(GetNew<IDependentObject>())
        .Any(item => SqlText.AreSame(item.SchemaName, module.SchemaName) && SqlText.AreSame(item.Name, module.Name));

    #endregion
}
