using System.Text;

namespace ExportToFile.Documentation.Markdown;

/// <summary>Writes a text of the database so that no character changes the page.</summary>
internal static class MarkdownText
{
    private static string SpecialCharacters { get; set; } = "\\`*_{}[]<>#|~&!$";

    /// <summary>The text stays on one line, because a line break would end a row or a heading.</summary>
    internal static string Escape(string text)
    {
        var result = new StringBuilder();
        foreach (var character in text.ReplaceLineEndings(" "))
        {
            if (SpecialCharacters.Contains(character))
                result.Append('\\');
            result.Append(char.IsControl(character) ? ' ' : character);
        }
        return result.ToString();
    }

    /// <summary>The fence is longer than any run of the same character in the code, so the code cannot close it.</summary>
    internal static string CreateCode(string code)
    {
        var (longest, current) = (0, 0);
        foreach (var character in code)
        {
            current = character == '`' ? current + 1 : 0;
            longest = Math.Max(longest, current);
        }
        var fence = new string('`', Math.Max(3, longest + 1));
        return $"{fence}sql\n{code.ReplaceLineEndings("\n").TrimEnd('\n')}\n{fence}\n";
    }
}
