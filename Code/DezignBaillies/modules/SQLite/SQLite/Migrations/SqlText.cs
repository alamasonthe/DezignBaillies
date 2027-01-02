using DezignBaillies.Contracts.Structure;

namespace SQLite.Migrations;

/// <summary>Writes names, strings and comments that are always correct, and finds the names that a SQL text uses.</summary>
internal static class SqlText
{
    internal static string Quote(string name) => $"\"{name.Replace("\"", "\"\"")}\"";

    internal static string GetText(string? text) => text is null ? "NULL" : $"'{text.Replace("'", "''")}'";

    internal static string Join(IEnumerable<string> names) => string.Join(", ", names.Select(Quote));

    // SQLite compares the names without the case of the ASCII letters. The other letters are always different.
    internal static bool AreSame(string? first, string? second) => first is not null && second is not null && GetAsciiLower(first) == GetAsciiLower(second);

    private static string GetAsciiLower(string text) => string.Concat(text.Select(character => char.IsAsciiLetterUpper(character) ? char.ToLowerInvariant(character) : character));

    /// <summary>The text on one line. A line break in a name would end the comment.</summary>
    internal static string GetLine(string text) => string.Join(' ', text.Split((char[])['\r', '\n', '\u0085', '\u2028', '\u2029'], StringSplitOptions.RemoveEmptyEntries));

    internal static string GetComment(string text) => string.Join(Environment.NewLine, text.ReplaceLineEndings("\n").Split('\n').Select(line => $"-- {line}".TrimEnd()));

    /// <summary>The text that SQLite keeps has no end mark. It can finish with a comment, which would hide this mark.</summary>
    internal static string Terminate(string definition) => definition.Split('\n')[^1].Contains("--") ? $"{definition}{Environment.NewLine};" : $"{definition};";

    /// <summary>The text contains this name, with or without quotes. It can be the name of something else.</summary>
    internal static bool Uses(string? text, string name) => text is not null && SqlWords.Read(text).Any(word => AreSame(SqlWords.GetName(word.Text), name));

    /// <summary>The text writes this table before the name of a column.</summary>
    internal static bool UsesAsOwner(string? text, string name)
    {
        var words = SqlWords.Read(text ?? "").Select(word => word.Text).ToList();
        return words.Zip(words.Skip(1)).Any(pair => pair.Second == "." && AreSame(SqlWords.GetName(pair.First), name));
    }

    internal static string? GetProperty(ISpecificDetails source, string name) => source.SpecificDatabaseObjectProperties.FirstOrDefault(property => property.Name == name)?.Value;
}
