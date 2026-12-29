using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;

namespace SQLite;

/// <summary>
/// SQLite only gives the text of a trigger, and it has already checked it. This text always starts with CREATE TRIGGER, a name,
/// an optional moment, then one event. Only these words are read, never the rest of the text.
/// </summary>
internal static class TriggerHeader
{
    // Returns null when these words are not the expected ones.
    internal static (TriggerTimingEnum Timing, TriggerEventEnum Event)? Read(string sql)
    {
        var words = GetWords(sql).Take(6).ToList();
        if (words.Count < 4 || !Is(words[0], "CREATE") || !Is(words[1], "TRIGGER"))
            return null;

        // Without moment, SQLite uses BEFORE.
        var (timing, position) = words[3].ToUpperInvariant() switch
        {
            "AFTER" => (TriggerTimingEnum.After, 4),
            "INSTEAD" => (TriggerTimingEnum.InsteadOf, 5),
            "BEFORE" => (TriggerTimingEnum.Before, 4),
            _ => (TriggerTimingEnum.Before, 3)
        };
        return words.ElementAtOrDefault(position)?.ToUpperInvariant() switch
        {
            "INSERT" => (timing, TriggerEventEnum.Insert),
            "UPDATE" => (timing, TriggerEventEnum.Update),
            "DELETE" => (timing, TriggerEventEnum.Delete),
            _ => null
        };
    }

    private static bool Is(string word, string expected) => string.Equals(word, expected, StringComparison.OrdinalIgnoreCase);

    // A name between quotes is one word, whatever it contains. The comments are ignored.
    private static IEnumerable<string> GetWords(string sql)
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
                    yield return sql[start..position];
            }
            else
            {
                while (position < sql.Length && IsNameCharacter(sql[position]))
                    position++;
                if (position == start)
                    position++;
                yield return sql[start..position];
            }
        }
    }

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
