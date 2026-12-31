namespace DezignBaillies.Application.Documentation;

/// <summary>The words that the sheets share.</summary>
internal static class DocumentationText
{
    internal static string Count(int count, string name) => count == 1 ? $"1 {name}" : $"{count} {GetPlural(name)}";

    internal static string GetPlural(string name) => name.EndsWith('x') ? $"{name}es" : $"{name}s";

    internal static string Capitalize(string text) => text.Length == 0 ? text : $"{char.ToUpperInvariant(text[0])}{text[1..]}";

    /// <summary>The name of a kind of objects, inside a sentence.</summary>
    internal static string Uncapitalize(string text) => text.Length == 0 ? text : $"{char.ToLowerInvariant(text[0])}{text[1..]}";

    /// <summary>An expression often comes on several lines, and SQL Server adds parentheses around it.</summary>
    internal static string GetExpression(string sql)
    {
        var text = string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        while (IsInParentheses(text))
            text = text[1..^1].Trim();
        return text;
    }

    // In "(a) + (b)", the first parenthesis does not close at the end. A parenthesis between quotes is only a text.
    private static bool IsInParentheses(string text)
    {
        if (text.Length < 3 || text[0] != '(' || text[^1] != ')')
            return false;

        var (depth, isQuoted) = (0, false);
        foreach (var (index, character) in text.Index())
        {
            if (character == '\'')
                isQuoted = !isQuoted;
            else if (!isQuoted && character is '(' or ')')
                depth += character == '(' ? 1 : -1;
            if (depth == 0)
                return index == text.Length - 1;
        }
        return false;
    }
}
