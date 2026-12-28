namespace SqlServer;

internal static class ColumnTypeText
{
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
