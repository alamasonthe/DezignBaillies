using System.Text.RegularExpressions;
using DezignBaillies.Contracts.Structure;

namespace PostgreSQL.Migrations;

/// <summary>Writes names, strings and comments that are always correct, and finds the names in the SQL that PostgreSQL writes.</summary>
internal static partial class SqlText
{
    #region Writing

    internal static string Quote(string name) => $"\"{name.Replace("\"", "\"\"")}\"";

    /// <summary>The schema is empty for the objects that belong to no schema.</summary>
    internal static string GetName(string? schemaName, string name) => schemaName is null ? Quote(name) : $"{Quote(schemaName)}.{Quote(name)}";

    internal static string GetName(ITable table) => GetName(table.SchemaName, table.Name);

    internal static string GetName(IView view) => GetName(view.SchemaName, view.Name);

    internal static string GetText(string text) => $"'{text.Replace("'", "''")}'";

    internal static string Join(IEnumerable<string> names) => string.Join(", ", names.Select(Quote));

    internal static string Join(IEnumerable<IColumn> columns) => Join(columns.Select(column => column.Name));

    /// <summary>The text on one line. A line break in a name would end the comment.</summary>
    internal static string GetLine(string text) => string.Join(' ', text.Split((char[])['\r', '\n', '\u0085', '\u2028', '\u2029'], StringSplitOptions.RemoveEmptyEntries));

    internal static string GetComment(string text) => string.Join(Environment.NewLine, text.ReplaceLineEndings("\n").Split('\n').Select(line => $"-- {line}".TrimEnd()));

    /// <summary>PostgreSQL ends some of its texts with a semicolon and not the others.</summary>
    internal static string End(string sql) => $"{sql.TrimEnd().TrimEnd(';')};";

    /// <summary>A block whose delimiter is not in its content.</summary>
    internal static string GetBlock(string content)
    {
        var delimiter = "$migration$";
        while (content.Contains(delimiter, StringComparison.Ordinal))
            delimiter = delimiter.Insert(1, "_");
        return $"DO {delimiter}\n{content}\n{delimiter};";
    }

    #endregion

    #region Reading

    internal static string? GetProperty(ISpecificDetails source, string name) => GetValue(source.SpecificDatabaseObjectProperties, name);

    internal static string? GetProperty(ISpecificDatabaseObject source, string name) => GetValue(source.Properties, name);

    // An analysis saved before a name changed still has the old one. Without it, the script would forget the property.
    private static string? GetValue(IList<ISpecificDatabaseObjectProperty> properties, string name) => (properties.FirstOrDefault(property => property.Name == name)
        ?? properties.FirstOrDefault(property => PropertyNames.OldNames.TryGetValue(name, out var oldName) && property.Name == oldName))?.Value;

    /// <summary>PostgreSQL adds quotation marks only to the names that need them, so both forms are searched.</summary>
    internal static bool Mentions(string? sql, string? schemaName, string name) => sql is not null
        && GetForms(name).Any(form => schemaName is null ? ContainsWord(sql, form, false) : GetForms(schemaName).Any(schema => ContainsWord(sql, $"{schema}.{form}", false)));

    /// <summary>The name of a column can be alone or after the one of its table.</summary>
    internal static bool MentionsColumn(string? sql, string name) => sql is not null && GetForms(name).Any(form => ContainsWord(sql, form, true));

    /// <summary>The names that follow this schema.</summary>
    internal static IEnumerable<string> FindNames(string sql, string schemaName) => Regex
        .Matches(sql, $"""(?<![\w$".])(?:{string.Join('|', GetForms(schemaName).Select(Regex.Escape))})\.(?:"(?<name>(?:[^"]|"")+)"|(?<name>[^\s(),;"'\[]+))""")
        .Select(match => match.Groups["name"].Value.Replace("\"\"", "\"")).Distinct();

    private static IEnumerable<string> GetForms(string name) => SimpleNameRegex().IsMatch(name) ? [name, Quote(name)] : [Quote(name)];

    private static bool ContainsWord(string sql, string word, bool canFollowPoint)
    {
        for (var index = sql.IndexOf(word, StringComparison.Ordinal); index >= 0; index = sql.IndexOf(word, index + 1, StringComparison.Ordinal))
        {
            var end = index + word.Length;
            if ((index == 0 || !(IsNamePart(sql[index - 1]) || (sql[index - 1] == '.' && !canFollowPoint))) && (end == sql.Length || !IsNamePart(sql[end])))
                return true;
        }
        return false;
    }

    private static bool IsNamePart(char character) => char.IsLetterOrDigit(character) || character is '_' or '$' or '"';

    /// <summary>Finds a text outside of the strings, of the quoted names and of the parentheses.</summary>
    /// <returns>-1 when it is not there.</returns>
    internal static int FindOutside(string sql, string searched, int start = 0)
    {
        var (depth, quote) = (0, '\0');
        for (var index = start; index < sql.Length; index++)
        {
            var character = sql[index];
            if (quote != '\0')
                quote = character == quote ? '\0' : quote;
            else if (depth == 0 && string.CompareOrdinal(sql, index, searched, 0, searched.Length) == 0)
                return index;
            else if (character is '\'' or '"')
                quote = character;
            else if (character is '(' or '[')
                depth++;
            else if (character is ')' or ']')
                depth--;
        }
        return -1;
    }

    internal static IList<string> Split(string? sql, string separator = ", ")
    {
        var parts = new List<string>();
        if (string.IsNullOrEmpty(sql))
            return parts;

        var start = 0;
        for (var end = FindOutside(sql, separator); end >= 0; end = FindOutside(sql, separator, start))
        {
            parts.Add(sql[start..end]);
            start = end + separator.Length;
        }
        parts.Add(sql[start..]);
        return parts;
    }

    /// <summary>Finds the columns of a list of names. A name can contain the separator, so the whole list must match.</summary>
    /// <returns>Null when a name is not one of the columns.</returns>
    internal static IList<string>? FindColumns(string? text, IList<IColumn> columns)
    {
        if (string.IsNullOrEmpty(text))
            return [];
        foreach (var name in columns.Select(column => column.Name).Where(name => text.StartsWith(name, StringComparison.Ordinal)))
        {
            var rest = text[name.Length..];
            if (rest.Length == 0)
                return [name];
            if (rest.StartsWith(", ", StringComparison.Ordinal) && FindColumns(rest[2..], columns) is { Count: > 0 } next)
                return [name, .. next];
        }
        return null;
    }

    /// <summary>The sequence of a default value, with the quotation marks that it needs, or null.</summary>
    internal static string? FindSequence(string? defaultExpression) =>
        defaultExpression is not null && SequenceRegex().Match(defaultExpression) is { Success: true } match ? match.Groups[1].Value.Replace("''", "'") : null;

    [GeneratedRegex("^[a-z_][a-z0-9_$]*$")]
    private static partial Regex SimpleNameRegex();

    [GeneratedRegex(@"nextval\('((?:[^']|'')+)'::regclass\)")]
    private static partial Regex SequenceRegex();

    #endregion
}
