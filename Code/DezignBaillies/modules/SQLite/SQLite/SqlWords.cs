using DezignBaillies.Contracts.Contributions;

namespace SQLite;

/// <summary>Cuts a SQL text into words, names between quotes and other characters.</summary>
internal static class SqlWords
{
    // A name between quotes is one word, whatever it contains. The comments are ignored.
    internal static IEnumerable<(string Text, int Start)> Read(string sql)
    {
        var spans = new SqlSyntax().Spans;
        var position = 0;
        while (position < sql.Length)
        {
            var start = position;
            if (char.IsWhiteSpace(sql[position]))
            {
                position++;
            }
            else if (spans.FirstOrDefault(span => string.CompareOrdinal(sql, start, span.Start, 0, span.Start.Length) == 0) is { } span)
            {
                position = GetEnd(sql, start, span);
                if (span.Kind != SqlSpanEnum.Comment)
                    yield return (sql[start..position], start);
            }
            else
            {
                while (position < sql.Length && IsNameCharacter(sql[position]))
                    position++;
                if (position == start)
                    position++;
                yield return (sql[start..position], start);
            }
        }
    }

    /// <summary>The name that a word gives, without its quotes.</summary>
    internal static string GetName(string word) => word.Length < 2 ? word : word[0] switch
    {
        '[' => word[1..^1],
        '"' or '`' or '\'' => word[1..^1].Replace($"{word[0]}{word[0]}", word[0].ToString()),
        _ => word
    };

    // SQLite accepts any character that is not in the ASCII table.
    private static bool IsNameCharacter(char character) => char.IsAsciiLetterOrDigit(character) || character is '_' or '$' || !char.IsAscii(character);

    private static int GetEnd(string sql, int start, ISqlSpan span)
    {
        var end = span.End ?? "\n";
        var position = start + span.Start.Length;
        while ((position = sql.IndexOf(end, position, StringComparison.Ordinal)) >= 0)
        {
            position += end.Length;
            if (!span.IsEndEscapedByDoubling || string.CompareOrdinal(sql, position, end, 0, end.Length) != 0)
                return position;
            position += end.Length;
        }

        return sql.Length;
    }
}
