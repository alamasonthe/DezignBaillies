using System.Globalization;
using Microsoft.Data.SqlClient;

namespace SqlServer;

/// <summary>Converts the values of a row into texts to show. The columns must be read in their order.</summary>
internal class ValueReader(SqlDataReader reader, int maximumTextLength)
{
    internal async Task<string?> ReadAsync(int index, CancellationToken cancellationToken)
    {
        if (await reader.IsDBNullAsync(index, cancellationToken))
            return null;

        var type = reader.GetDataTypeName(index);
        switch (type)
        {
            case "char" or "nchar" or "varchar" or "nvarchar" or "text" or "ntext":
                return ReadText(index);
            case "xml" or "json":
                return Cut(reader.GetString(index));
            case "decimal" or "numeric":
                // A decimal of SQL Server can have more digits than the one of .NET.
                return reader.GetSqlDecimal(index).ToString();
            case "binary" or "varbinary" or "image" or "timestamp" or "rowversion":
                return ReadBinary(index, cancellationToken);
        }

        // The types geography, geometry and hierarchyid have the name of their database, and need a library that the application does not have.
        return type.Contains(".sys.", StringComparison.OrdinalIgnoreCase) ? ReadBinary(index, cancellationToken) : Convert(reader.GetValue(index), type);
    }

    private string ReadText(int index)
    {
        var buffer = new char[maximumTextLength + 1];
        var length = 0;
        while (length < buffer.Length && reader.GetChars(index, length, buffer, length, buffer.Length - length) is > 0 and var count)
            length += (int)count;
        return Cut(new string(buffer, 0, length));
    }

    private string ReadBinary(int index, CancellationToken cancellationToken)
    {
        var buffer = new byte[81920];
        long length = 0;
        while (reader.GetBytes(index, length, buffer, 0, buffer.Length) is > 0 and var count)
        {
            cancellationToken.ThrowIfCancellationRequested();
            length += count;
        }
        return $"Binary, {length} bytes";
    }

    private string Cut(string text) => text.Length <= maximumTextLength ? text : $"{text[..maximumTextLength]}…";

    private string Convert(object value, string type) => value switch
    {
        string text => Cut(text),
        byte[] bytes => $"Binary, {bytes.Length} bytes",
        bool isTrue => isTrue ? "1" : "0",
        DateTime date => date.ToString(type switch
        {
            "date" => "yyyy-MM-dd",
            "smalldatetime" => "yyyy-MM-dd HH:mm",
            "datetime" => "yyyy-MM-dd HH:mm:ss.fff",
            _ => "yyyy-MM-dd HH:mm:ss.FFFFFFF"
        }, CultureInfo.InvariantCulture),
        DateTimeOffset date => date.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF zzz", CultureInfo.InvariantCulture),
        IFormattable other => other.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? ""
    };
}
