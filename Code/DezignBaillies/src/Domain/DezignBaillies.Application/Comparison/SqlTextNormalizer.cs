using System.Text.RegularExpressions;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Sql;

namespace DezignBaillies.Application.Comparison;

/// <summary>
/// Gives the same result for two SQL texts that only differ by their spacing outside the strings and the delimited names.
/// Without the dialect, these parts cannot be recognized, so only the ends of the lines are ignored.
/// </summary>
internal partial class SqlTextNormalizer(ISqlSyntax? syntax)
{
    // The longest start wins, as with N'text'.
    private IList<ISqlSpan> Spans { get; set; } = syntax?.Spans.OrderByDescending(span => span.Start.Length).ToList() ?? [];

    private string NameCharacters { get; set; } = (syntax?.NameCharacters ?? "") + (syntax?.VariablePrefixes ?? "");

    internal string Normalize(string text)
    {
        if (syntax is null)
            return LineEndRegex().Replace(text, "\n").TrimEnd();

        var parts = new List<string>();
        Read(text, parts);

        // This character cannot be in a SQL text, so two parts never look like one.
        return string.Join('\0', parts);
    }

    [GeneratedRegex(@"[ \t]*\r?\n")]
    private static partial Regex LineEndRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpacingRegex();

    private void Read(string text, List<string> parts)
    {
        var position = 0;
        while (position < text.Length)
        {
            var start = position;
            if (char.IsWhiteSpace(text[position]))
            {
                position++;
            }
            else if (FindSpan(text, position) is { } found)
            {
                position = GetEnd(text, found);
                var content = text[start..position];
                if (found.Span.Kind == SqlSpanEnum.Code)
                    ReadCode(content, found.ContentStart - start, found.End!, parts);
                else
                    parts.Add(found.Span.Kind == SqlSpanEnum.Comment ? SpacingRegex().Replace(content, " ").Trim() : content);
            }
            else
            {
                while (position < text.Length && IsNameCharacter(text[position]))
                    position++;
                if (position == start)
                    position++;
                parts.Add(text[start..position]);
            }
        }
    }

    // The code between the delimiters has its own strings and comments.
    private void ReadCode(string content, int start, string end, List<string> parts)
    {
        var isClosed = content.Length >= start + end.Length && content.EndsWith(end, StringComparison.Ordinal);
        parts.Add(content[..start]);
        Read(content[start..(isClosed ? content.Length - end.Length : content.Length)], parts);
        if (isClosed)
            parts.Add(end);
    }

    private bool IsNameCharacter(char character) => char.IsLetterOrDigit(character) || character == '_' || NameCharacters.Contains(character);

    private (ISqlSpan Span, int ContentStart, string? End)? FindSpan(string text, int position)
    {
        foreach (var span in Spans)
        {
            if (!span.IsTagged)
            {
                if (string.Compare(text, position, span.Start, 0, span.Start.Length, StringComparison.OrdinalIgnoreCase) == 0)
                    return (span, position + span.Start.Length, span.End);
                continue;
            }

            // The tag is a name before the last character of the start. The same one is in the end.
            var prefix = span.Start[..^1];
            if (string.CompareOrdinal(text, position, prefix, 0, prefix.Length) != 0)
                continue;
            var tagEnd = position + prefix.Length;
            while (tagEnd < text.Length && (char.IsLetter(text[tagEnd]) || text[tagEnd] == '_' || (tagEnd > position + prefix.Length && char.IsDigit(text[tagEnd]))))
                tagEnd++;
            if (tagEnd < text.Length && text[tagEnd] == span.Start[^1])
                return (span, tagEnd + 1, $"{span.End![..^1]}{text[(position + prefix.Length)..tagEnd]}{span.End[^1]}");
        }
        return null;
    }

    private static int GetEnd(string text, (ISqlSpan Span, int ContentStart, string? End) found)
    {
        var (span, position, end) = found;
        var depth = 1;
        while (position < text.Length)
        {
            if (end is null)
            {
                if (text[position] is '\r' or '\n')
                    return position;
                position++;
            }
            else if (span.EscapeCharacter == text[position])
            {
                position += 2;
            }
            else if (string.CompareOrdinal(text, position, end, 0, end.Length) == 0)
            {
                position += end.Length;
                if (span.IsEndEscapedByDoubling && string.CompareOrdinal(text, position, end, 0, end.Length) == 0)
                    position += end.Length;
                else if (--depth == 0)
                    return position;
            }
            else if (span.IsNested && string.CompareOrdinal(text, position, span.Start, 0, span.Start.Length) == 0)
            {
                depth++;
                position += span.Start.Length;
            }
            else
            {
                position++;
            }
        }
        return text.Length;
    }
}
