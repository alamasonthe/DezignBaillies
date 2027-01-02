using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Structure;

namespace PostgreSQL.Migrations;

/// <summary>Finds what the chosen differences change, and refuses the ones that cannot work without another one.</summary>
internal class MigrationPlan
{
    internal IDatabaseStructure Reference { get; set; }
    internal IDatabaseStructure Compared { get; set; }
    internal IList<ObjectChange> Changes { get; set; }

    /// <summary>The chosen differences that the script does not handle, and why.</summary>
    internal IList<(ObjectChange Change, string Reason)> Refused { get; set; } = [];

    private IDictionary<object, object> Replacements { get; set; } = new Dictionary<object, object>(ReferenceEqualityComparer.Instance);

    // The parts of each table and of each view, in both structures.
    private IDictionary<object, IList<TablePart>> Parts { get; set; } = new Dictionary<object, IList<TablePart>>(ReferenceEqualityComparer.Instance);

    private IDictionary<object, TablePart> PartsBySource { get; set; } = new Dictionary<object, TablePart>(ReferenceEqualityComparer.Instance);

    internal MigrationPlan(IDatabaseMigration migration)
    {
        Reference = migration.Comparison.Reference;
        Compared = migration.Comparison.Compared;
        Changes = migration.Differences.Where(difference => difference.State != DifferenceEnum.NotComparable).Select(difference => new ObjectChange(difference)).ToList();
        foreach (var structure in new[] { Reference, Compared })
        {
            var factory = new TablePartFactory(structure);
            foreach (var table in GetTables(structure))
                Parts.Add(table, factory.GetParts(table));
            foreach (var view in GetViews(structure))
                Parts.Add(view, factory.GetParts(view));
        }
        foreach (var part in Parts.Values.SelectMany(parts => parts))
            PartsBySource.Add(part.Source, part);

        JoinRoutines();
        FindRefused();
    }

    /// <summary>A plan without any change, to write the objects of this structure as they are.</summary>
    internal MigrationPlan(IDatabaseStructure structure)
    {
        Reference = Compared = structure;
        Changes = [];
        var factory = new TablePartFactory(structure);
        foreach (var table in GetTables(structure))
            Parts.Add(table, factory.GetParts(table));
    }

    #region Structures

    internal static IEnumerable<ITable> GetTables(IDatabaseStructure structure) => structure.Tables;

    internal static IEnumerable<IView> GetViews(IDatabaseStructure structure) => structure.Views;

    /// <summary>The functions and the procedures.</summary>
    internal static IEnumerable<IDependentObject> GetRoutines(IDatabaseStructure structure) =>
        structure.Functions.Concat<IDependentObject>(structure.Procedures);

    internal static IEnumerable<ISpecificDatabaseObject> GetSpecificDatabaseObjects(IDatabaseStructure structure, string type) =>
        structure.SpecificDatabaseObjects.Where(item => item.SpecificDatabaseObjectType == type);

    // The names that PostgreSQL writes with their schema.
    private static IEnumerable<(string? SchemaName, string Name)> GetNames(IDatabaseStructure structure) => GetNames(GetTables(structure).Concat<object>(GetViews(structure))
        .Concat(GetRoutines(structure)).Concat(GetSpecificDatabaseObjects(structure, SpecificDatabaseObjectTypeNames.Sequence)).Concat(GetSpecificDatabaseObjects(structure, SpecificDatabaseObjectTypeNames.Type)));

    private static IEnumerable<(string? SchemaName, string Name)> GetNames(IEnumerable<object> objects) => objects.Select(source => source switch
    {
        ITable table => (table.SchemaName, table.Name),
        IView view => (view.SchemaName, view.Name),
        IDependentObject routine => (routine.SchemaName, new RoutineText(routine).Name),
        ISpecificDatabaseObject item => (item.SchemaName, item.Name),
        _ => ("", "")
    });

    internal IList<TablePart> GetParts(object owner) => Parts[owner];

    #endregion

    #region Result of the script

    /// <summary>The object as it must be at the end: the one of the reference when the user chose it, otherwise the present one.</summary>
    internal T GetFinal<T>(T compared) where T : class => Replacements.TryGetValue(compared, out var reference) ? (T)reference : compared;

    internal TablePart GetFinal(TablePart compared) => Replacements.TryGetValue(compared.Source, out var reference) && PartsBySource.TryGetValue(reference, out var part) ? part : compared;

    internal bool IsChosen(object compared) => Replacements.ContainsKey(compared);

    /// <summary>The chosen objects that the compared database does not have.</summary>
    /// <param name="owner">Only the ones of this table or view of the compared database. All of them when it is null.</param>
    internal IEnumerable<T> GetNew<T>(object? owner = null) => Changes
        .Where(change => change is { Compared: null, Reference: T } && (owner is null || change.Difference.ComparedOwner == owner)).Select(change => (T)change.Reference!);

    internal IEnumerable<TablePart> GetNewParts(object owner) => GetNew<object>(owner).Where(PartsBySource.ContainsKey).Select(source => PartsBySource[source]);

    internal IEnumerable<ObjectChange> GetRemoved<T>() => Changes.Where(change => change is { Reference: null, Compared: T });

    /// <summary>The table with this name in the compared database, or among the new ones that the user chose.</summary>
    internal ITable? FindTable(ITable table) => GetTables(Compared).Concat(GetNew<ITable>()).FirstOrDefault(item => item.SchemaName == table.SchemaName && item.Name == table.Name);

    /// <summary>The columns that the table has at the end, even the ones that only the compared database has.</summary>
    private IList<IColumn> GetFinalColumns(ITable table) => FindTable(table) is { } found ? [.. found.Columns.Select(GetFinal), .. GetNew<IColumn>(found)] : [];

    internal static IList<ITable> GetParents(ITable table, IDatabaseStructure structure)
    {
        var text = SqlText.GetProperty(table, PropertyNames.PartitionOf) ?? SqlText.GetProperty(table, PropertyNames.InheritsFrom);
        return text is null ? [] : GetTables(structure).Where(parent => parent != table && SqlText.Mentions(text, parent.SchemaName, parent.Name)).ToList();
    }

    /// <summary>The column comes from the table that this one completes or inherits from.</summary>
    internal bool IsInherited(ITable compared, string columnName) => GetParents(compared, Compared).Any(parent =>
        parent.Columns.Concat(GetTables(Reference).FirstOrDefault(item => item.SchemaName == parent.SchemaName && item.Name == parent.Name)?.Columns ?? []).Any(column => column.Name == columnName));

    /// <summary>A sequence that belongs to no column already has the name of the one that this column needs.</summary>
    internal bool HasSequence(IColumn column) => GetSpecificDatabaseObjects(Compared, SpecificDatabaseObjectTypeNames.Sequence).Any(item => SqlText.Mentions(column.ColumnDefault, item.SchemaName, item.Name));

    #endregion

    #region Routines

    // The analysis adds the types of the parameters to a name only when several routines share it. So the same routine can have two names.
    private void JoinRoutines()
    {
        var present = GetRoutines(Compared).ToList();
        foreach (var change in Changes.Where(change => change is { Compared: null, Reference: IDependentObject and not IView }).ToList())
        {
            var routine = (IDependentObject)change.Reference!;
            var text = new RoutineText(routine);
            var same = present.FirstOrDefault(item => item.SchemaName == routine.SchemaName && new RoutineText(item) is var other && other.Name == text.Name && other.HasSameTypes(text));
            if (same is null || Changes.Any(other => other.Compared == same && other.Reference is not null))
                continue;

            if (Changes.FirstOrDefault(other => other.Compared == same) is { } removal)
                Changes.Remove(removal);
            if (same is IProcedure != routine is IProcedure)
                Refuse(change, "The database has a function and the model a procedure, or the opposite, with this name and these parameters. Delete the present one first.");
            else if (same.Definition == routine.Definition)
                Refuse(change, "The database already has it. Its name only looks different because the number of routines with this name is not the same.");
            else
                change.Compared = same;
        }
    }

    #endregion

    #region Refused differences

    private void Refuse(ObjectChange change, string reason)
    {
        Refused.Add((change, reason));
        Changes.Remove(change);
    }

    // Without one difference, another one can become impossible too.
    private void FindRefused()
    {
        var isComplete = false;
        while (!isComplete)
        {
            Replacements.Clear();
            foreach (var change in Changes.Where(change => change is { Reference: not null, Compared: not null }))
                Replacements.Add(change.Compared!, change.Reference!);
            var found = Changes.Select(change => (Change: change, Reason: GetObstacle(change))).Where(item => item.Reason is not null).ToList();
            foreach (var (change, reason) in found)
                Refuse(change, reason!);
            isComplete = found.Count == 0;
        }
    }

    private string? GetObstacle(ObjectChange change)
    {
        if (change.Difference.ComparedOwner is ITable owner && GetInheritedReason(change, owner) is { } reason)
            return reason;
        if (change.Reference is null || change is { Reference: ITable, Compared: ITable })
            return null;

        return change switch
        {
            { Reference: ITable table, Compared: null } when SqlText.GetProperty(table, PropertyNames.Kind) == PropertyNames.ForeignTable =>
                "It is a foreign table, and the structure does not contain its server and its options.",
            { Reference: ITable table, Compared: null } => GetParentReason(table),
            { Reference: IDependentObject { Definition: null } } => "PostgreSQL does not give the SQL text of an aggregate function.",
            { Reference: IColumn reference, Compared: IColumn compared } => GetColumnObstacle(reference, compared, (ITable)change.Difference.ComparedOwner!),
            _ => null
        } ?? (PartsBySource.TryGetValue(change.Reference, out var part) ? GetPartObstacle(part, change) : null)
            ?? GetMissingReason(GetMissing(change)) ?? GetNewValueReason(GetReferences(change.Reference));
    }

    private string? GetInheritedReason(ObjectChange change, ITable table)
    {
        var isInherited = (change.Reference ?? change.Compared) switch
        {
            IColumn column => IsInherited(table, column.Name),
            IPrimaryKey => SqlText.GetProperty(table, PropertyNames.PartitionOf) is not null && GetParents(table, Compared).Any(parent => FindReference(parent)?.PrimaryKey is not null || parent.PrimaryKey is not null),
            _ => false
        };
        return isInherited ? "It comes from the table that this one completes or inherits from, and PostgreSQL changes it with that table." : null;
    }

    // A partition or an inherited table receives the columns of its table as they are now.
    private string? GetParentReason(ITable table)
    {
        var names = GetParents(table, Reference).Where(parent => FindTable(parent) is not null && GetFinalColumns(parent) is var columns
            && parent.Columns.Any(column => columns.FirstOrDefault(item => item.Name == column.Name) is not { } present || HasOtherType(column, present))).Select(SqlText.GetName).ToList();
        return names.Count == 0 ? null : $"It receives columns that are not like the ones of the model from {string.Join(", ", names)}. The changes of these columns must be chosen too, and be possible.";
    }

    private ITable? FindReference(ITable compared) => GetTables(Reference).FirstOrDefault(item => item.SchemaName == compared.SchemaName && item.Name == compared.Name);

    private string? GetColumnObstacle(IColumn reference, IColumn compared, ITable table)
    {
        if (reference.IsGenerated && !compared.IsGenerated)
            return "It becomes a computed column. The present values would be lost, so the script does not replace it.";
        if (compared.IsGenerated && !reference.IsGenerated && SqlText.GetProperty(compared, PropertyNames.IsStored) == "No")
            return "It is no longer computed, but its present values are not stored. The column must be created again, then filled.";
        if (reference.IsNullable && !compared.IsNullable && table.PrimaryKey is { } key && GetFinal(key).Columns.Any(column => column.Name == compared.Name))
            return "It must accept NULL, but the present primary key uses it. Delete this key first.";
        if (!HasOtherType(reference, compared))
            return null;
        if (SqlText.MentionsColumn(SqlText.GetProperty(table, PropertyNames.PartitionKey), compared.Name))
            return "PostgreSQL cannot change the type of a column that is in the partition key.";

        var names = GetTables(Compared).SelectMany(item => item.ForeignKeys.Select(GetFinal).Select(final => (Table: item, Key: final)))
            .Where(item => item.Key.ColumnPairs.Any(pair => IsSame(item.Table, pair.ReferencingColumn) || IsSame(item.Key.ReferencedTable, pair.ReferencedColumn)) && HasOtherTypes(item.Table, item.Key))
            .Select(item => SqlText.Quote(item.Key.Name!)).ToList();
        if (names.Count > 0)
            return $"Its type changes from {compared.DataType} to {reference.DataType}, but a column that a foreign key links to it keeps a type that PostgreSQL cannot compare with it: {string.Join(", ", names)}.";
        if (TypeComparer.AreComparable(reference.DataType, compared.DataType))
            return null;

        var users = GetOwnUsers(compared, table).ToList();
        return users.Count == 0 ? null
            : $"Its type changes from {compared.DataType} to {reference.DataType}, but these objects use it and are not like the ones of the model, so they may not work with the new type: {string.Join(", ", users)}. Change or delete them first.";

        bool IsSame(ITable other, IColumn column) => other.SchemaName == table.SchemaName && other.Name == table.Name && column.Name == compared.Name;
    }

    // The model proves that its own objects work with the type that it has.
    private IEnumerable<string> GetOwnUsers(IColumn compared, ITable table)
    {
        var modules = GetViews(Compared).Concat(GetRoutines(Compared)).Where(module => !IsChosen(module) && module.Dependencies?.ColumnUsages.TryGetValue(table, out var columns) == true
            && columns?.Contains(compared) != false && !GetViews(Reference).Concat(GetRoutines(Reference)).Any(item => item.SchemaName == module.SchemaName && item.Name == module.Name && item.Definition == module.Definition));
        var model = FindReference(table);
        var parts = GetParts(table).Where(part => !IsChosen(part.Source) && part.Source is not IForeignKey && SqlText.MentionsColumn(part.Creation, compared.Name)
            && (model is null || GetParts(model).All(item => item.Name != part.Name || item.Creation != part.Creation)));
        var generated = table.Columns.Where(column => column.IsGenerated && !IsChosen(column) && SqlText.MentionsColumn(column.GenerationExpression, compared.Name)
            && model?.Columns.Any(item => item.Name == column.Name && item.GenerationExpression == column.GenerationExpression) != true);
        return modules.Select(module => SqlText.GetName(module.SchemaName, module.Name)).Concat(parts.Select(part => SqlText.Quote(part.Name))).Concat(generated.Select(column => SqlText.Quote(column.Name)));
    }

    internal static bool HasOtherType(IColumn reference, IColumn compared) => ColumnText.GetType(reference) != ColumnText.GetType(compared);

    private bool HasOtherTypes(ITable table, IForeignKey key) => key.ColumnPairs.Any(pair => FindFinalType(table, pair.ReferencingColumn) is { } source
        && FindFinalType(key.ReferencedTable, pair.ReferencedColumn) is { } referenced && !TypeComparer.AreComparable(source, referenced));

    private string? FindFinalType(ITable table, IColumn column) => GetFinalColumns(table).FirstOrDefault(item => item.Name == column.Name)?.DataType;

    /// <summary>Why a part of the reference cannot be created, or null.</summary>
    /// <param name="change">Null for a part of a new table or view.</param>
    internal string? GetPartObstacle(TablePart part, ObjectChange? change)
    {
        if (part.Source is IForeignKey key && FindOwner(part.Source) is ITable table && FindTable(key.ReferencedTable) is not null)
        {
            if (HasOtherTypes(table, key))
                return "PostgreSQL could not compare the types of the two columns that it links. Their changes must be chosen too, and be possible.";
            if (GetMissing(part).Count == 0 && !HasKey(key.ReferencedTable, key.ColumnPairs.Select(pair => pair.ReferencedColumn)))
                return "The columns that it references need a primary key or a unique constraint, which is missing and was not chosen.";
        }
        if (change is { Compared: { } compared, Difference.ComparedOwner: ITable owner } && PartsBySource.TryGetValue(compared, out var old) && old.KeyColumns.Count > 0)
        {
            var broken = GetTables(Compared).SelectMany(item => item.ForeignKeys).Select(GetFinal).Where(item => FindTable(item.ReferencedTable) == owner
                && old.KeyColumns.ToHashSet().SetEquals(item.ColumnPairs.Select(pair => pair.ReferencedColumn.Name)) && !HasKey(owner, item.ColumnPairs.Select(pair => pair.ReferencedColumn))).ToList();
            if (broken.Count > 0)
                return $"These foreign keys need the present columns: {SqlText.Join(broken.Select(item => item.Name!))}.";
        }
        return GetMissingReason(GetMissing(part)) ?? GetNewValueReason(part.Creation);
    }

    // A foreign key references a primary key, a unique constraint or a unique index.
    private bool HasKey(ITable table, IEnumerable<IColumn> columns)
    {
        var names = columns.Select(column => column.Name).ToHashSet();
        var found = FindTable(table)!;
        return GetParts(found).Select(GetFinal).Concat(GetNewParts(found)).Any(part => part.KeyColumns.Count > 0 && names.SetEquals(part.KeyColumns));
    }

    private object? FindOwner(object source) => Parts.FirstOrDefault(item => item.Value.Any(part => part.Source == source)).Key;

    private static string? GetMissingReason(IList<string> missing) => missing.Count == 0 ? null : $"It needs what is missing or has another type, and was not chosen or cannot be done: {string.Join(", ", missing)}.";

    private IList<string> GetMissing(ObjectChange change)
    {
        var references = GetReferences(change.Reference!);
        return [.. GetMissingNames(references), .. change switch
        {
            { Reference: IColumn { IsGenerated: true } column, Difference.ReferenceOwner: ITable table } => GetMissingColumns(table, column.GenerationExpression),
            { Reference: IColumn column } => GetMissingSequence(column),
            { Reference: ITable table } => table.Columns.SelectMany(GetMissingSequence),
            { Reference: IDependentObject module } => GetMissingColumns(module),
            _ => []
        }];
    }

    private IList<string> GetMissing(TablePart part)
    {
        IEnumerable<string> columns = FindOwner(part.Source) is ITable table ? GetMissingColumns(table, part.Creation) : [];
        if (part.Source is IForeignKey key)
            columns = columns.Concat(GetMissingColumns(key.ReferencedTable, SqlText.Join(key.ColumnPairs.Select(pair => pair.ReferencedColumn))));
        return GetMissingNames(part.Creation).Concat(columns).Distinct().ToList();
    }

    private IEnumerable<string> GetMissingNames(string sql) => GetNames(Reference).Where(name => SqlText.Mentions(sql, name.SchemaName, name.Name))
        .Except(GetNames(Compared)).Except(GetNames(GetNew<object>())).Select(name => SqlText.GetName(name.SchemaName, name.Name)).Concat(GetMissingExtensions(sql));

    // The analysis does not read what an extension contains. A name that it does not know in the schema of an extension comes from it.
    private IEnumerable<string> GetMissingExtensions(string sql)
    {
        var present = GetSpecificDatabaseObjects(Compared, SpecificDatabaseObjectTypeNames.Extension).Concat(GetNew<ISpecificDatabaseObject>()).Select(item => item.Name).ToHashSet();
        foreach (var extension in GetSpecificDatabaseObjects(Reference, SpecificDatabaseObjectTypeNames.Extension).Where(item => !present.Contains(item.Name)))
        {
            var schema = SqlText.GetProperty(extension, PropertyNames.Schema) ?? "";
            var sequences = GetTables(Reference).SelectMany(table => table.Columns).Select(column => SqlText.FindSequence(column.ColumnDefault));
            var known = GetNames(Reference).Where(name => name.SchemaName == schema).Select(name => name.Name).ToHashSet();
            foreach (var name in SqlText.FindNames(sql, schema).Where(name => !known.Contains(name) && !sequences.Any(sequence => SqlText.Mentions(sequence, schema, name))))
                yield return $"{SqlText.GetName(schema, name)}, probably from the extension {SqlText.Quote(extension.Name)}";
        }
    }

    private IEnumerable<string> GetMissingColumns(ITable reference, string? sql)
    {
        if (FindTable(reference) is not { } found)
            return [];
        var existing = GetFinalColumns(found);
        return reference.Columns.Where(column => !existing.Any(item => item.Name == column.Name && TypeComparer.AreComparable(item.DataType, column.DataType)) && SqlText.MentionsColumn(sql, column.Name)).Select(column => $"{SqlText.GetName(reference)}.{SqlText.Quote(column.Name)}");
    }

    // The default value can use the sequence of another column.
    private IEnumerable<string> GetMissingSequence(IColumn column)
    {
        if (ColumnText.IsSerial(column) || SqlText.FindSequence(column.ColumnDefault) is not { } sequence || GetSpecificDatabaseObjects(Reference, SpecificDatabaseObjectTypeNames.Sequence).Concat(GetSpecificDatabaseObjects(Compared, SpecificDatabaseObjectTypeNames.Sequence))
            .Any(item => SqlText.Mentions(column.ColumnDefault, item.SchemaName, item.Name)))
            return [];

        var isKnown = GetTables(Compared).SelectMany(table => table.Columns).Concat(GetNew<IColumn>()).Concat(GetNew<ITable>().SelectMany(table => table.Columns))
            .Any(item => ColumnText.IsSerial(item) && SqlText.FindSequence(item.ColumnDefault) == sequence);
        return isKnown ? [] : [$"the sequence {sequence}"];
    }

    private IEnumerable<string> GetMissingColumns(IDependentObject module)
    {
        var columns = module.Dependencies?.ColumnUsages.Where(item => item.Value is not null && FindTable(item.Key) is not null)
            .SelectMany(item => GetMissingColumns(item.Key, SqlText.Join(item.Value!))) ?? [];

        // A view that keeps its present columns.
        var views = GetViews(Reference).Where(view => view != module && SqlText.Mentions(module.Definition, view.SchemaName, view.Name));
        return columns.Concat(views.SelectMany(view => GetViews(Compared).FirstOrDefault(item => item.SchemaName == view.SchemaName && item.Name == view.Name) is not { } present || IsChosen(present) ? []
            : view.Columns.Where(column => present.Columns.All(item => item.Name != column.Name) && SqlText.MentionsColumn(module.Definition, column.Name))
                .Select(column => $"{SqlText.GetName(view)}.{SqlText.Quote(column.Name)}")));
    }

    // PostgreSQL adds a value to an enumeration, but refuses to use it before the end of the transaction.
    private string? GetNewValueReason(string sql)
    {
        foreach (var reference in GetSpecificDatabaseObjects(Reference, SpecificDatabaseObjectTypeNames.Type).Where(type => SqlText.GetProperty(type, PropertyNames.Kind) == PropertyNames.Enumeration))
        {
            var present = GetSpecificDatabaseObjects(Compared, SpecificDatabaseObjectTypeNames.Type).FirstOrDefault(type => type.SchemaName == reference.SchemaName && type.Name == reference.Name);
            if (present is null || !SqlText.Mentions(sql, reference.SchemaName, reference.Name))
                continue;

            var value = SqlText.Split(SqlText.GetProperty(reference, PropertyNames.Values)).Except(SqlText.Split(SqlText.GetProperty(present, PropertyNames.Values)))
                .FirstOrDefault(value => sql.Contains($"{value}::", StringComparison.Ordinal));
            if (value is not null)
                return IsChosen(present) ? $"It uses the new value {value} of the type {SqlText.GetName(reference.SchemaName, reference.Name)}. PostgreSQL accepts it only when this script is finished. Then read the structure of the database and make another script."
                    : $"It uses the value {value} of the type {SqlText.GetName(reference.SchemaName, reference.Name)}, which is missing and was not chosen.";
        }
        return null;
    }

    /// <summary>SQL that names all that an object uses.</summary>
    internal string GetReferences(object source) => source switch
    {
        ITable table => string.Join('\n', table.Columns.Select(ColumnText.GetDefinition)
            .Concat(GetParts(table).Where(part => !part.IsLate).Select(part => part.Creation))
            .Append(SqlText.GetProperty(table, PropertyNames.InheritsFrom)).Append(SqlText.GetProperty(table, PropertyNames.PartitionOf)).Append(SqlText.GetProperty(table, PropertyNames.PartitionKey))),
        IColumn column => ColumnText.GetDefinition(column),
        IView view => view.Definition ?? "",
        IDependentObject routine => new RoutineText(routine).References,
        ISpecificDatabaseObject { Table: null, View: null } item => string.Join('\n', item.Properties.Select(property => property.Value)),
        _ => PartsBySource.TryGetValue(source, out var part) ? part.Creation : ""
    };

    #endregion
}
