using DezignBaillies.Contracts.Structure;

namespace PostgreSQL.Migrations;

/// <summary>
/// Finds what must be removed for a moment, because it prevents PostgreSQL from making a change. All these objects belong to the compared database.
/// </summary>
internal class RebuiltObjects
{
    private MigrationPlan Plan { get; set; }

    /// <summary>Views, functions and procedures to delete, then to create again.</summary>
    internal ISet<object> Modules { get; set; } = CreateSet();

    /// <summary>Sources of the keys, constraints, indexes, triggers, rules and policies to delete, then to create again.</summary>
    internal ISet<object> Parts { get; set; } = CreateSet();

    /// <summary>Computed columns to delete, then to create again.</summary>
    internal ISet<object> GeneratedColumns { get; set; } = CreateSet();

    /// <summary>Columns whose default value is removed, then given again.</summary>
    internal ISet<object> Defaults { get; set; } = CreateSet();

    // Columns whose type changes.
    private ISet<object> ConvertedColumns { get; set; } = CreateSet();

    internal RebuiltObjects(MigrationPlan plan)
    {
        Plan = plan;
        if (plan.Changes.Count == 0)
            return;

        var count = -1;
        while (count != Count)
        {
            count = Count;
            foreach (var table in MigrationPlan.GetTables(plan.Compared))
                FindIn(table);
            foreach (var module in MigrationPlan.GetViews(plan.Compared).Concat(MigrationPlan.GetRoutines(plan.Compared)).Where(IsModuleRebuilt))
                Modules.Add(module);
            foreach (var view in MigrationPlan.GetViews(plan.Compared))
                Parts.UnionWith(plan.GetParts(view).Where(part => HasOtherContent(part) || UsesRebuilt(part.Creation)).Select(part => part.Source));
        }
    }

    private static HashSet<object> CreateSet() => new(ReferenceEqualityComparer.Instance);

    private int Count => Modules.Count + Parts.Count + GeneratedColumns.Count + Defaults.Count + ConvertedColumns.Count;

    private bool IsTouched(IColumn column) => ConvertedColumns.Contains(column) || GeneratedColumns.Contains(column);

    // The object cannot stay when a module that it uses is deleted.
    private bool UsesRebuilt(string? sql) => Modules.Cast<IDependentObject>()
        .Any(module => SqlText.Mentions(sql, module.SchemaName, module is IView ? module.Name : new RoutineText(module).Name));

    #region Tables

    private void FindIn(ITable table)
    {
        var parents = MigrationPlan.GetParents(table, Plan.Compared);
        foreach (var column in table.Columns)
        {
            var final = Plan.GetFinal(column);
            var isTouchedAbove = parents.SelectMany(parent => parent.Columns).Any(item => item.Name == column.Name && IsTouched(item));
            if (column.IsGenerated && final.IsGenerated)
            {
                if (isTouchedAbove || Plan.IsChosen(column) || UsesRebuilt(column.GenerationExpression)
                    || table.Columns.Any(item => IsTouched(item) && item != column && SqlText.MentionsColumn(column.GenerationExpression, item.Name)))
                    GeneratedColumns.Add(column);
                continue;
            }

            if (isTouchedAbove || MigrationPlan.HasOtherType(final, column))
                ConvertedColumns.Add(column);
            if (!column.IsGenerated && column.ColumnDefault is not null && (MigrationPlan.HasOtherType(final, column) || UsesRebuilt(column.ColumnDefault)))
                Defaults.Add(column);
        }

        Parts.UnionWith(Plan.GetParts(table).Where(part => IsPartRebuilt(part, table)).Select(part => part.Source));
    }

    private bool IsPartRebuilt(TablePart part, ITable table)
    {
        if (HasOtherContent(part) || UsesRebuilt(part.Creation))
            return true;
        if (part.Source is IForeignKey key)
            return key.ColumnPairs.Any(pair => IsTouched(pair.ReferencingColumn) || IsTouched(pair.ReferencedColumn)) || Plan.GetParts(key.ReferencedTable)
                .Any(other => other.KeyColumns.Count > 0 && Parts.Contains(other.Source) && other.KeyColumns.ToHashSet().SetEquals(key.ColumnPairs.Select(pair => pair.ReferencedColumn.Name)));

        // PostgreSQL itself builds the indexes and the constraints again when a type changes.
        var isKept = part.ConstraintText is not null || part.Source is IIndex;
        if (table.Columns.Any(column => (isKept ? GeneratedColumns.Contains(column) : IsTouched(column)) && SqlText.MentionsColumn(part.Creation, column.Name)))
            return true;

        // A rule or a policy can also read other tables.
        return part.Source is ISpecificDatabaseObject && !isKept && MigrationPlan.GetTables(Plan.Compared)
            .Any(other => other != table && SqlText.Mentions(part.Creation, other.SchemaName, other.Name) && other.Columns.Any(column => IsTouched(column) && SqlText.MentionsColumn(part.Creation, column.Name)));
    }

    /// <summary>The name of a primary key and the state of a trigger can change alone.</summary>
    private bool HasOtherContent(TablePart part) => Plan.IsChosen(part.Source) && Plan.GetFinal(part) is var final && !IsRenamed(part, final) && !IsOnlySwitched(part, final);

    internal static bool IsRenamed(TablePart part, TablePart final) => part.Source is IPrimaryKey && part.Name != final.Name && part.ConstraintText == final.ConstraintText;

    internal static bool IsOnlySwitched(TablePart part, TablePart final) => part.Creation == final.Creation && part.Disabling != final.Disabling;

    #endregion

    #region Views, functions and procedures

    private bool IsModuleRebuilt(IDependentObject module) => UsesTouched(module)
        || (module is IView or { Definition: not null } && UsesRebuilt(Plan.GetReferences(module)))
        || (Plan.IsChosen(module) && !CanReplace(module, Plan.GetFinal(module)));

    private bool UsesTouched(IDependentObject module) => module.Dependencies is { } used && used.Tables.Any(table => table.Columns.Any(IsTouched)
        && (!used.ColumnUsages.TryGetValue(table, out var columns) || columns is null || columns.Any(IsTouched)));

    // "Create or replace" only adds columns at the end of a view, and keeps the parameters and the result of a routine.
    private static bool CanReplace(IDependentObject compared, IDependentObject reference)
    {
        if (compared is not IView present || reference is not IView wanted)
            return new RoutineText(compared).Header == new RoutineText(reference).Header;
        return !IsMaterialized(present) && !IsMaterialized(wanted) && present.Columns.Count > 0
            && present.Columns.Count <= wanted.Columns.Count && present.Columns.Zip(wanted.Columns).All(pair => pair.First.Name == pair.Second.Name && pair.First.DataType == pair.Second.DataType);
    }

    internal static bool IsMaterialized(IView view) => view.Definition?.StartsWith("CREATE MATERIALIZED VIEW ", StringComparison.Ordinal) == true;

    #endregion
}
