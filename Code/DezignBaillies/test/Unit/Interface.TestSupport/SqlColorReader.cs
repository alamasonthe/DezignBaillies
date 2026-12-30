using System.Windows.Media;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Views.Controls;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Highlighting;

namespace TestSupport;

/// <summary>The words of a SQL text that have a color, with the name of this color.</summary>
public static class SqlColorReader
{
    public static IList<string> GetColors(string text, ISqlSyntax syntax)
    {
        var document = new TextDocument(text);
        using var highlighter = new DocumentHighlighter(document, new SqlHighlighting(syntax));
        return document.Lines
            .SelectMany(line => highlighter.HighlightLine(line.LineNumber).Sections)
            .Where(section => section.Color?.Foreground is not null && section.Length > 0)
            .Select(section => $"{document.GetText(section)}:{section.Color.Name.Replace("App.Code", "")}")
            .ToList();
    }
}
