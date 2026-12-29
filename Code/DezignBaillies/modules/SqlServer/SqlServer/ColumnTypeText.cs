using Microsoft.Data.SqlClient;

namespace SqlServer;

/// <summary>Reads and writes the type of a column, of a parameter or of any other object that has one.</summary>
internal static class ColumnTypeText
{
    // The name of a user-defined type is hidden without permission. Its base type is then shown.
    /// <returns>The four columns to select for <see cref="Read"/>.</returns>
    internal static string GetColumns(string alias) => $"""
        COALESCE(TYPE_NAME({alias}.user_type_id), TYPE_NAME({alias}.system_type_id), 'unknown'),
        CAST({alias}.max_length AS int), CAST({alias}.precision AS int), CAST({alias}.scale AS int)
        """;

    /// <param name="index">Position of the first of the four columns.</param>
    internal static string Read(SqlDataReader row, int index) =>
        Create(row.GetString(index), row.GetInt32(index + 1), row.GetInt32(index + 2), row.GetInt32(index + 3));

    /// <summary>Returns the type as it is written in a CREATE TABLE statement.</summary>
    /// <param name="maxLength">Size in bytes, or -1 for the types without limit.</param>
    internal static string Create(string name, int maxLength, int precision, int scale) => name switch
    {
        "char" or "varchar" or "binary" or "varbinary" => $"{name}({GetLength(maxLength, 1)})",
        "nchar" or "nvarchar" => $"{name}({GetLength(maxLength, 2)})",
        "decimal" or "numeric" => $"{name}({precision},{scale})",
        "datetime2" or "datetimeoffset" or "time" => $"{name}({scale})",
        _ => name
    };

    private static string GetLength(int maxLength, int bytesPerCharacter) =>
        maxLength == -1 ? "max" : (maxLength / bytesPerCharacter).ToString();
}
