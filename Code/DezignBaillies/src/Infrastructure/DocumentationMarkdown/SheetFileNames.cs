using System.Text.RegularExpressions;
using DezignBaillies.Contracts.Documentation;

namespace DocumentationMarkdown;

/// <summary>Chooses a file for each sheet. Two objects never have the same one, even when only their case or a forbidden character distinguishes them.</summary>
internal static class SheetFileNames
{
    private static int LongestName { get; set; } = 100;

    internal static IDictionary<IObjectSheet, string> CreatePaths(IDatabaseDocumentation documentation)
    {
        var paths = new Dictionary<IObjectSheet, string>();
        foreach (var chapter in documentation.Chapters)
        {
            var folder = CreateFileName(chapter.Title).ToLowerInvariant();

            // A name that needs no change is given first, so it stays the same in the next export.
            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var sheet in chapter.Sheets.OrderBy(sheet => CreateFileName(sheet.Name) != sheet.Name))
            {
                var name = CreateFileName(sheet.Name);
                var uniqueName = name;
                for (var number = 2; !usedNames.Add(uniqueName); number++)
                    uniqueName = $"{name}-{number}";
                paths.Add(sheet, $"{folder}/{uniqueName}.md");
            }
        }
        return paths;
    }

    // The rules of Windows, which are the strictest. They are written here, because the ones of .NET change with the system.
    private static string CreateFileName(string name)
    {
        var text = Regex.Replace(name, """[\x00-\x1F\x7F<>:"/\\|?*]""", "_", RegexOptions.None, TimeSpan.FromSeconds(1));
        if (text.Length > LongestName)
            text = text[..LongestName];

        // Half of a character made of two parts cannot be written.
        if (char.IsHighSurrogate(text.LastOrDefault()))
            text = text[..^1];
        text = text.Trim(' ', '.');
        var isReserved = Regex.IsMatch(text, @"^(CON|PRN|AUX|NUL|COM\d|LPT\d)?(\.|$)", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
        return isReserved ? $"_{text}" : text;
    }
}
