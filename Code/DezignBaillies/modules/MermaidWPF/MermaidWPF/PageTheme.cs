using System.Windows.Media;

namespace MermaidWPF;

/// <summary>Gives the colors of the application to the page.</summary>
internal static class PageTheme
{
    /// <returns>The JSON message expected by viewer.js.</returns>
    internal static string CreateMessage(Color background, Color text, Color border, Color accent, Color surface, Color controlBorder, Color hover)
    {
        // Mermaid adapts the colors of the diagram to a light or a dark page.
        var scheme = GetBrightness(background) < GetBrightness(text) ? "dark" : "light";
        return $$"""
            {"scheme":"{{scheme}}","background":"{{GetCode(background)}}","text":"{{GetCode(text)}}","border":"{{GetCode(border)}}","accent":"{{GetCode(accent)}}","surface":"{{GetCode(surface)}}","controlBorder":"{{GetCode(controlBorder)}}","hover":"{{GetCode(hover)}}"}
            """;
    }

    private static double GetBrightness(Color color) => 0.299 * color.R + 0.587 * color.G + 0.114 * color.B;

    private static string GetCode(Color color) => $"#{color.R:x2}{color.G:x2}{color.B:x2}";
}
