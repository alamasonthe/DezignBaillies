using DezignBaillies.Contracts.Structure;

namespace SqlServer.Migrations;

/// <summary>Writes names, strings and comments that are always correct, whatever the characters of the names.</summary>
internal static class SqlText
{
    internal static string Quote(string name) => $"[{name.Replace("]", "]]")}]";

    /// <summary>The schema is empty for the objects that belong to no schema.</summary>
    internal static string GetName(string? schemaName, string name) => schemaName is null ? Quote(name) : $"{Quote(schemaName)}.{Quote(name)}";

    internal static string GetName(ITable table) => GetName(table.SchemaName, table.Name);

    internal static string GetText(string text) => $"N'{text.Replace("'", "''")}'";

    internal static string Join(IEnumerable<IColumn> columns) => string.Join(", ", columns.Select(column => Quote(column.Name)));

    internal static bool AreSame(string? first, string? second) => string.Equals(first, second, StringComparison.OrdinalIgnoreCase);

    /// <summary>The text on one line. A line break in a name would end the comment.</summary>
    internal static string GetLine(string text) => string.Join(' ', text.Split((char[])['\r', '\n', '\u0085', '\u2028', '\u2029'], StringSplitOptions.RemoveEmptyEntries));

    internal static string GetComment(string text) => string.Join(Environment.NewLine, text.ReplaceLineEndings("\n").Split('\n').Select(line => $"-- {line}".TrimEnd()));

    /// <summary>SQL Server writes the names between brackets in the expressions that it keeps.</summary>
    internal static bool Uses(string? expression, string name) => expression?.Contains(Quote(name), StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>Finds the columns of a list of names. A name can contain the separator, so the whole list must match.</summary>
    /// <returns>Null when a name is not one of the columns.</returns>
    internal static IList<IColumn>? FindColumns(string text, IList<IColumn> columns)
    {
        if (text.Length == 0)
            return [];
        foreach (var column in columns.Where(column => text.StartsWith(column.Name, StringComparison.OrdinalIgnoreCase)))
        {
            var rest = text[column.Name.Length..];
            if (rest.Length == 0)
                return [column];
            if (rest.StartsWith(", ", StringComparison.Ordinal) && FindColumns(rest[2..], columns) is { Count: > 0 } next)
                return [column, .. next];
        }
        return null;
    }

    internal static string? GetProperty(ISpecificDetails source, string name) => GetValue(source.SpecificDatabaseObjectProperties, name);

    internal static string? GetProperty(ISpecificDatabaseObject source, string name) => GetValue(source.Properties, name);

    // An analysis saved before a name changed still has the old one. Without it, the script would forget the property.
    private static string? GetValue(IList<ISpecificDatabaseObjectProperty> properties, string name) => (properties.FirstOrDefault(property => property.Name == name)
        ?? properties.FirstOrDefault(property => PropertyNames.OldNames.TryGetValue(name, out var oldName) && property.Name == oldName))?.Value;
}
