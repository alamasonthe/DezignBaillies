using DezignBaillies.Contracts.Structure;

namespace PostgreSQL.Migrations;

/// <summary>Writes the definition of a column.</summary>
internal static class ColumnText
{
    /// <summary>A sequence that belongs to the column gives its numbers, in its default value. PostgreSQL calls it "serial".</summary>
    internal static bool IsSerial(IColumn column) => GetAutoIncrementKind(column) == PropertyNames.Serial && SqlText.FindSequence(column.DefaultExpression) is not null;

    internal static bool IsIdentity(IColumn column) => GetAutoIncrementKind(column) is { } kind && kind != PropertyNames.Serial;

    internal static string? GetAutoIncrementKind(IColumn column) => column.IsAutoIncrement ? SqlText.GetProperty(column, PropertyNames.AutoIncrementKind) : null;

    internal static string? GetCollation(IColumn column) => SqlText.GetProperty(column, PropertyNames.Collation);

    /// <summary>The type and the collation, which can only change together.</summary>
    internal static string GetType(IColumn column) => $"{column.DataType}{(GetCollation(column) is { } collation ? $" COLLATE {collation}" : "")}";

    internal static string GetDefinition(IColumn column)
    {
        var value = column.IsComputed ? $" GENERATED ALWAYS AS ({column.ComputedExpression}) {(SqlText.GetProperty(column, PropertyNames.IsStored) == "No" ? "VIRTUAL" : "STORED")}"
            : IsIdentity(column) ? $" {GetIdentity(column)}"
            : column.DefaultExpression is { } expression ? $" DEFAULT ({expression})" : "";
        return $"{SqlText.Quote(column.Name)} {GetType(column)}{value}{(column.IsNullable ? "" : " NOT NULL")}";
    }

    internal static string GetIdentity(IColumn column) => $"{GetAutoIncrementKind(column)} AS IDENTITY ({GetNumbering(column)})";

    /// <summary>A sequence normally starts at its limit, so another start also moves this limit.</summary>
    internal static string GetNumbering(IColumn column)
    {
        var (start, step) = (GetStart(column), GetStep(column));
        var limit = step > 0 && start < 1 ? $" MINVALUE {start}" : step < 0 && start > -1 ? $" MAXVALUE {start}" : "";
        return $"START WITH {start} INCREMENT BY {step}{limit}";
    }

    internal static long GetStart(IColumn column) => GetNumber(column, PropertyNames.AutoIncrementStart);

    internal static long GetStep(IColumn column) => GetNumber(column, PropertyNames.AutoIncrementStep);

    private static long GetNumber(IColumn column, string name) => long.TryParse(SqlText.GetProperty(column, name), out var number) ? number : 1;

    /// <summary>The sequence of a "serial" column must exist before the column.</summary>
    internal static string GetSequenceCreation(IColumn column) =>
        $"CREATE SEQUENCE {SqlText.FindSequence(column.DefaultExpression)}{(TypeComparer.IsInteger(column.DataType) ? $" AS {column.DataType}" : "")} {GetNumbering(column)};";

    internal static string GetSequenceOwner(IColumn column, string tableName) => $"ALTER SEQUENCE {SqlText.FindSequence(column.DefaultExpression)} OWNED BY {tableName}.{SqlText.Quote(column.Name)};";
}
