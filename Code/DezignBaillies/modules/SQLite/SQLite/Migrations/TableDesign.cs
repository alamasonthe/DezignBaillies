using DezignBaillies.Contracts.Structure;

namespace SQLite.Migrations;

/// <summary>What a table contains, at one moment of the migration, and the SQL that creates it. Its parts can come from both databases.</summary>
internal class TableDesign
{
    private static IList<string> ConflictActions { get; set; } = ["ROLLBACK", "ABORT", "FAIL", "IGNORE", "REPLACE"];
    private static IList<string> StrictTypes { get; set; } = ["INT", "INTEGER", "REAL", "TEXT", "BLOB", "ANY"];

    internal string Name { get; set; }
    internal IList<IColumn> Columns { get; set; }
    internal IPrimaryKey? PrimaryKey { get; set; }
    internal IList<IForeignKey> ForeignKeys { get; set; }
    internal IList<IUniqueConstraint> UniqueConstraints { get; set; }
    internal IList<ICheckConstraint> CheckConstraints { get; set; }
    internal IList<IIndex> Indexes { get; set; }
    internal IList<ITrigger> Triggers { get; set; }
    internal bool IsStrict { get; set; }
    internal bool IsWithoutRowId { get; set; }

    // The rules ON CONFLICT of the keys. The ones of NOT NULL are with their field.
    private string ConflictRules { get; set; } = "";

    /// <summary>The key was written INTEGER PRIMARY KEY DESC. It is then an ordinary field, and not the number of the row.</summary>
    internal bool IsKeyDescending { get; set; }

    internal TableDesign(ITable table)
    {
        Name = table.Name;
        Columns = table.Columns.ToList();
        PrimaryKey = table.PrimaryKey;
        ForeignKeys = table.ForeignKeys.ToList();
        UniqueConstraints = table.UniqueConstraints.ToList();
        CheckConstraints = table.CheckConstraints.ToList();
        Indexes = table.Indexes.ToList();
        Triggers = table.Triggers.ToList();
        SetOptions(table);
        IsKeyDescending = HasDescendingKey(table);
    }

    // For the number of the row, the analysis says that it never accepts NULL.
    internal static bool HasDescendingKey(ITable table) => SqlText.GetProperty(table, PropertyNames.IsWithoutRowId) != "Yes"
        && table.PrimaryKey is { Columns: [{ IsNullable: true } column] } && SqlText.AreSame(column.DataType, "INTEGER");

    internal void SetOptions(ITable table)
    {
        IsStrict = SqlText.GetProperty(table, PropertyNames.IsStrict) == "Yes";
        IsWithoutRowId = SqlText.GetProperty(table, PropertyNames.IsWithoutRowId) == "Yes";
        ConflictRules = SqlText.GetProperty(table, PropertyNames.OnConflict) ?? "";
    }

    internal TableDesign Copy()
    {
        var copy = (TableDesign)MemberwiseClone();
        copy.Columns = Columns.ToList();
        copy.ForeignKeys = ForeignKeys.ToList();
        copy.UniqueConstraints = UniqueConstraints.ToList();
        copy.CheckConstraints = CheckConstraints.ToList();
        copy.Indexes = Indexes.ToList();
        copy.Triggers = Triggers.ToList();
        return copy;
    }

    #region Questions

    internal IColumn? FindColumn(string name) => Columns.FirstOrDefault(column => SqlText.AreSame(column.Name, name));

    internal bool IsInKey(IColumn column) => PrimaryKey?.Columns.Any(item => SqlText.AreSame(item.Name, column.Name)) == true;

    /// <summary>The key is the number that SQLite gives to each row.</summary>
    internal bool HasRowIdKey => !IsWithoutRowId && HasIntegerKey && !IsKeyDescending;

    private bool HasIntegerKey => PrimaryKey is { Columns.Count: 1 } key && SqlText.AreSame(FindColumn(key.Columns[0].Name)?.DataType, "INTEGER");

    private bool IsWrittenDescending => IsKeyDescending && HasIntegerKey && !IsWithoutRowId;

    /// <summary>A foreign key can reference these fields.</summary>
    internal bool HasKey(IEnumerable<string> names)
    {
        var wanted = names.ToList();
        return Matches(PrimaryKey?.Columns.Select(column => column.Name))
            || UniqueConstraints.Any(constraint => Matches(constraint.Columns.Select(column => column.Name)))
            || Indexes.Any(index => index is { IsUnique: true, IsFiltered: false } && index.Columns.All(item => item.Column is not null) && Matches(index.Columns.Select(item => item.Column!.Name)));

        bool Matches(IEnumerable<string>? found) => found?.ToList() is { } columns && columns.Count == wanted.Count
            && columns.All(column => wanted.Any(name => SqlText.AreSame(name, column)));
    }

    internal string? FindAutoIncrementProblem()
    {
        var column = Columns.FirstOrDefault(column => column.IsAutoIncrement);
        return column is null || (HasRowIdKey && IsInKey(column)) ? null
            : $"The field {SqlText.Quote(column.Name)} is auto-incremented. SQLite accepts it only for an INTEGER field that is the whole primary key, in a table with ROWID.";
    }

    internal string? FindOptionProblem()
    {
        if (IsWithoutRowId && PrimaryKey is null)
            return "A table WITHOUT ROWID needs a primary key.";
        var others = IsStrict ? Columns.Where(column => !StrictTypes.Any(type => SqlText.AreSame(type, column.DataType))).ToList() : [];
        return others.Count == 0 ? null : $"A STRICT table does not accept the type of these fields: {SqlText.Join(others.Select(column => column.Name))}.";
    }

    /// <summary>An old analysis gives ON CONFLICT without its rule. The rule can also belong to a constraint that this table does not have.</summary>
    internal string? FindConflictProblem()
    {
        var rest = $", {ConflictRules}";
        foreach (var rule in UniqueConstraints.Select(constraint => GetUniqueRule(constraint.Columns)).Append(PrimaryKey is null ? null : "PRIMARY KEY").OfType<string>())
        {
            foreach (var action in ConflictActions)
                rest = rest.Replace($", {action} for {rule}", "");
        }
        return rest is "" or ", " && Columns.All(column => SqlText.GetProperty(column, PropertyNames.OnConflict) is null || GetConflict(column).Length > 0) ? null
            : "The analysis does not tell which rule its ON CONFLICT belongs to, or this rule was not chosen. An old analysis does not tell it: analyze the databases again.";
    }

    #endregion

    #region SQL

    private static string GetConflict(IColumn column) => GetConflict(SqlText.GetProperty(column, PropertyNames.OnConflict) ?? "", "NOT NULL");

    private static string GetConflict(string rules, string rule) =>
        ConflictActions.Where(action => $", {rules}, ".Contains($", {action} for {rule}, ", StringComparison.Ordinal)).Select(action => $" ON CONFLICT {action}").FirstOrDefault() ?? "";

    private static string GetUniqueRule(IList<IColumn> columns) => $"UNIQUE ({string.Join(", ", columns.Select(column => column.Name))})";

    internal string GetCreation(string name)
    {
        var lines = Columns.Select(GetDefinition).ToList();
        if (PrimaryKey is { } key && !IsKeyInColumn)
            lines.Add($"PRIMARY KEY ({JoinNames(key.Columns)}){GetConflict(ConflictRules, "PRIMARY KEY")}");
        lines.AddRange(UniqueConstraints.Select(constraint => $"{GetNamePart(constraint.Name)}UNIQUE ({JoinNames(constraint.Columns)}){GetConflict(ConflictRules, GetUniqueRule(constraint.Columns))}"));
        lines.AddRange(CheckConstraints.Select(constraint => $"{GetNamePart(constraint.Name)}CHECK ({constraint.Expression})"));
        lines.AddRange(ForeignKeys.Select(key => $"FOREIGN KEY ({JoinNames(key.ColumnPairs.Select(pair => pair.SourceColumn))}) {GetReference(key)}"));
        var options = new[] { IsStrict ? "STRICT" : null, IsWithoutRowId ? "WITHOUT ROWID" : null }.OfType<string>().ToList();
        return $"""
            CREATE TABLE {SqlText.Quote(name)}
            (
                {string.Join($",{Environment.NewLine}    ", lines)}
            ){(options.Count == 0 ? "" : $" {string.Join(", ", options)}")};
            """;
    }

    // SQLite accepts AUTOINCREMENT, and gives a meaning to DESC, only beside the field.
    private bool IsKeyInColumn => IsWrittenDescending || (HasRowIdKey && FindColumn(PrimaryKey!.Columns[0].Name)!.IsAutoIncrement);

    private string GetDefinition(IColumn column)
    {
        var key = IsKeyInColumn && IsInKey(column) ? $" PRIMARY KEY{(IsWrittenDescending ? " DESC" : "")}{GetConflict(ConflictRules, "PRIMARY KEY")}{(column.IsAutoIncrement ? " AUTOINCREMENT" : "")}" : "";
        return GetDefinition(column, key, IsInKey(column) && HasRowIdKey);
    }

    /// <summary>The field alone, as ALTER TABLE adds it.</summary>
    internal static string GetDefinition(IColumn column, string key, bool isRowId)
    {
        var parts = new List<string> { SqlText.Quote(column.Name) };
        if (column.DataType.Length > 0)
            parts.Add(column.DataType);
        var conflict = GetConflict(column);
        if (!column.IsNullable && (!isRowId || conflict.Length > 0))
            parts.Add($"NOT NULL{conflict}");
        if (column.DefaultExpression is { } value)
            parts.Add($"DEFAULT {GetDefault(value)}");
        if (SqlText.GetProperty(column, PropertyNames.Collation) is { } collation)
            parts.Add($"COLLATE {SqlText.Quote(collation)}");
        if (column.IsComputed)
            parts.Add($"GENERATED ALWAYS AS ({column.ComputedExpression}) {(SqlText.GetProperty(column, PropertyNames.IsStored) == "Yes" ? "STORED" : "VIRTUAL")}");
        return string.Join(' ', parts) + key;
    }

    // SQLite gives a calculation without the parentheses that it needs. A single word can need to stay without them.
    private static string GetDefault(string value)
    {
        var words = SqlWords.Read(value).Select(word => word.Text).ToList();
        return words.Count == 1 || (words.Count == 2 && words[0] is "+" or "-") ? value : $"({value})";
    }

    internal static string GetReference(IForeignKey key)
    {
        var isDeferred = SqlText.GetProperty(key, PropertyNames.IsDeferred)?.StartsWith("Yes", StringComparison.Ordinal) == true;
        return $"REFERENCES {SqlText.Quote(key.ReferencedTable.Name)} ({JoinNames(key.ColumnPairs.Select(pair => pair.ReferencedColumn))})"
            + $"{GetAction("DELETE", key.DeleteAction)}{GetAction("UPDATE", key.UpdateAction)}{(isDeferred ? " DEFERRABLE INITIALLY DEFERRED" : "")}";
    }

    private static string GetAction(string moment, ReferentialActionEnum? action) => action switch
    {
        ReferentialActionEnum.Restrict => $" ON {moment} RESTRICT",
        ReferentialActionEnum.Cascade => $" ON {moment} CASCADE",
        ReferentialActionEnum.SetNull => $" ON {moment} SET NULL",
        ReferentialActionEnum.SetDefault => $" ON {moment} SET DEFAULT",
        _ => ""
    };

    private static string GetNamePart(string? name) => name is null ? "" : $"CONSTRAINT {SqlText.Quote(name)} ";

    private static string JoinNames(IEnumerable<IColumn> columns) => SqlText.Join(columns.Select(column => column.Name));

    /// <summary>A name that SQLite accepts for the number of the row, or null when the fields use all of them.</summary>
    internal string? GetRowIdName() => new[] { "rowid", "_rowid_", "oid" }.FirstOrDefault(name => FindColumn(name) is null);

    #endregion

    #region Checks

    // The same text comes from the design and from the database, through the temporary views of the script. So one comparison is enough.
    internal MigrationCommand CreateFieldsCheck(string description) => MigrationCommand.CreateCheck(description,
        $"(SELECT Fields FROM temp.migration_fields WHERE TableName = {SqlText.GetText(Name)})",
        SqlText.GetText(string.Join(" | ", Columns.Select(column =>
            $"{column.Name}, {column.DataType}, {(column.IsNullable && !IsInKey(column) ? 0 : 1)}, {GetKeyPosition(column)}, {GetHidden(column)}, {column.DefaultExpression}"))));

    /// <summary>What the table has beside its fields, and what a new one would lose if the analysis did not know it.</summary>
    internal MigrationCommand CreatePartsCheck(string description)
    {
        var keys = UniqueConstraints.Select(constraint => constraint.Columns).ToList();
        if (PrimaryKey is { } key && !HasRowIdKey)
            keys.Add(key.Columns);
        var collations = keys.SelectMany(columns => columns).Count(column => SqlText.GetProperty(column, PropertyNames.Collation) is not null);
        var names = Indexes.Select(index => index.Name).Concat(Triggers.Select(trigger => trigger.Name)).Order(StringComparer.Ordinal);
        return MigrationCommand.CreateCheck(description, $"(SELECT Parts FROM temp.migration_parts WHERE TableName = {SqlText.GetText(Name)})",
            SqlText.GetText($"{ForeignKeys.Count} foreign keys, {(IsWrittenDescending ? 1 : 0)} descending, {collations} collations, indexes and triggers: {string.Join(", ", names)}"));
    }

    private int GetKeyPosition(IColumn column) =>
        (PrimaryKey?.Columns.Select((item, index) => (item, index)).Where(pair => SqlText.AreSame(pair.item.Name, column.Name)).Select(pair => pair.index + 1).FirstOrDefault()).GetValueOrDefault();

    private static int GetHidden(IColumn column) => !column.IsComputed ? 0 : SqlText.GetProperty(column, PropertyNames.IsStored) == "Yes" ? 3 : 2;

    #endregion
}
