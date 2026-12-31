using DezignBaillies.Contracts.Structure;

namespace SqlServer.Migrations;

/// <summary>Writes the parts of a table as they are in the commands CREATE TABLE and ALTER TABLE.</summary>
/// <param name="types">The alias types that the script can use. The analysis gives their name without their schema.</param>
internal class TableText(IList<ISpecificObject> types)
{
    private static IList<string> BuiltInTypes { get; set; } = [.. new SqlSyntax().Types.Select(type => type.ToLowerInvariant()), "sysname"];

    #region Columns

    internal string GetDataType(IColumn column)
    {
        if (BuiltInTypes.Contains(TypeComparer.GetBaseName(column.DataType)))
            return column.DataType;

        var type = types.FirstOrDefault(item => SqlText.AreSame(item.Name, column.DataType));
        return type is null ? SqlText.Quote(column.DataType) : SqlText.GetName(type.SchemaName, type.Name);
    }

    /// <summary>The type, the collation and whether NULL is accepted: what ALTER COLUMN can change.</summary>
    internal string GetTypeAndRule(IColumn column)
    {
        var collation = SqlText.GetProperty(column, PropertyNames.Collation);
        return $"{GetDataType(column)}{(collation is null ? "" : $" COLLATE {collation}")} {(column.IsNullable ? "NULL" : "NOT NULL")}";
    }

    /// <param name="period">Whether the row starts or ends to be valid with this column, for a table that keeps its history.</param>
    internal string GetDefinition(IColumn column, string? period = null)
    {
        if (column.IsComputed)
        {
            var isStored = SqlText.GetProperty(column, PropertyNames.IsStored) == "Yes";
            return $"{SqlText.Quote(column.Name)} AS ({column.ComputedExpression}){(isStored ? " PERSISTED" : "")}{(isStored && !column.IsNullable ? " NOT NULL" : "")}";
        }

        var collation = SqlText.GetProperty(column, PropertyNames.Collation);
        var parts = new List<string?>
        {
            SqlText.Quote(column.Name),
            GetDataType(column),
            collation is null ? null : $"COLLATE {collation}",
            column.IsAutoIncrement ? GetAutoIncrement(column) : null,
            period is null ? null : $"GENERATED ALWAYS AS ROW {period}",
            column.IsNullable ? "NULL" : "NOT NULL",
            HasOwnDefault(column) ? $"DEFAULT ({column.DefaultExpression})" : null
        };
        return string.Join(' ', parts.OfType<string>());
    }

    private static string GetAutoIncrement(IColumn column) =>
        $"IDENTITY({SqlText.GetProperty(column, PropertyNames.AutoIncrementStart) ?? "1"}, {SqlText.GetProperty(column, PropertyNames.AutoIncrementStep) ?? "1"})";

    /// <summary>A default can also be a separate object bound to the column, a deprecated feature. Its text is then a whole command.</summary>
    internal static bool HasOwnDefault(IColumn column) => column.DefaultExpression is not null && !HasBoundDefault(column);

    internal static bool HasBoundDefault(IColumn column) => column.DefaultExpression?.TrimStart().StartsWith("CREATE", StringComparison.OrdinalIgnoreCase) == true;

    #endregion

    #region Keys, constraints and indexes

    internal static string GetKey(IPrimaryKey key, bool canBeClustered = true) => $"PRIMARY KEY {GetKeyKind(key, canBeClustered)} ({SqlText.Join(key.Columns)})";

    internal static string GetKey(IUniqueConstraint constraint, bool canBeClustered = true) => $"UNIQUE {GetKeyKind(constraint, canBeClustered)} ({SqlText.Join(constraint.Columns)})";

    internal static string GetCheck(ICheckConstraint constraint) => $"CHECK ({constraint.Expression})";

    internal static string GetForeignKey(IForeignKey key) =>
        $"FOREIGN KEY ({SqlText.Join(key.ColumnPairs.Select(pair => pair.SourceColumn))}) REFERENCES {SqlText.GetName(key.ReferencedTable)} "
        + $"({SqlText.Join(key.ColumnPairs.Select(pair => pair.ReferencedColumn))}) ON DELETE {GetAction(key.DeleteAction)} ON UPDATE {GetAction(key.UpdateAction)}";

    private static string GetAction(ReferentialActionEnum? action) => action switch
    {
        ReferentialActionEnum.Cascade => "CASCADE",
        ReferentialActionEnum.SetNull => "SET NULL",
        ReferentialActionEnum.SetDefault => "SET DEFAULT",
        _ => "NO ACTION"
    };

    private static string GetKind(ISpecificDetails source) => (SqlText.GetProperty(source, PropertyNames.IndexKind) ?? "").ToUpperInvariant();

    // A table has only one clustered index.
    private static string GetKeyKind(ISpecificDetails source, bool canBeClustered) => canBeClustered ? GetKind(source) : "NONCLUSTERED";

    internal static bool IsClustered(ISpecificDetails source) => GetKind(source).StartsWith("CLUSTERED", StringComparison.Ordinal);

    /// <summary>The start of the constraint. SQL Server chooses the name when the reference has none of its own.</summary>
    internal static string GetNamePart(string? name, bool? isGenerated) => name is null || isGenerated == true ? "" : $"CONSTRAINT {SqlText.Quote(name)} ";

    internal static bool IsEnabled(ISpecificDetails source) => SqlText.GetProperty(source, PropertyNames.Enabled) != "No";

    internal static bool IsChecked(ISpecificDetails source) => SqlText.GetProperty(source, PropertyNames.AllRowsChecked) != "No";

    /// <summary>The columns of an index that are not in its key, or null when their names are not found.</summary>
    internal static IList<IColumn>? GetIncludedColumns(IIndex index, IList<IColumn> columns) =>
        SqlText.FindColumns(SqlText.GetProperty(index, PropertyNames.IncludedColumns) ?? "", columns);

    /// <summary>For example, an XML or a spatial index has other properties that the analysis does not read.</summary>
    internal static bool CanWrite(IIndex index) => GetKind(index) is "CLUSTERED" or "NONCLUSTERED" or "CLUSTERED COLUMNSTORE" or "NONCLUSTERED COLUMNSTORE"
        && (!index.IsFiltered || index.FilterExpression is not null);

    /// <returns>Null for an index that the script cannot create.</returns>
    internal static string? GetIndex(IIndex index, string ownerName, IList<IColumn> columns, bool canBeClustered = true)
    {
        if (!CanWrite(index) || GetIncludedColumns(index, columns) is not { } included)
            return null;

        var start = $"{SqlText.Quote(index.Name)} ON {ownerName}";
        var filter = index.IsFiltered ? $" WHERE ({index.FilterExpression})" : "";
        var keys = string.Join(", ", index.Columns.Select(item => $"{SqlText.Quote(item.Column?.Name ?? "")}{(item.IsDescending ? " DESC" : "")}"));
        return GetKind(index) switch
        {
            "CLUSTERED COLUMNSTORE" => canBeClustered ? $"CREATE CLUSTERED COLUMNSTORE INDEX {start};" : null,
            "NONCLUSTERED COLUMNSTORE" => $"CREATE NONCLUSTERED COLUMNSTORE INDEX {start} ({SqlText.Join(included)}){filter};",
            _ => $"CREATE {(index.IsUnique ? "UNIQUE " : "")}{GetKeyKind(index, canBeClustered)} INDEX {start} ({keys})"
                + $"{(included.Count == 0 ? "" : $" INCLUDE ({SqlText.Join(included)})")}{filter};"
        };
    }

    #endregion
}
