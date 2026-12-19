using System.Collections.Concurrent;

namespace DesignSystem.Icons;

public class IconService : IIconService
{
    private static Lazy<FluentFont> Regular = new(() => new FluentFont("Regular"));
    private static Lazy<FluentFont> Filled = new(() => new FluentFont("Filled"));
    private static ConcurrentDictionary<string, VectorIcon> Cache = new(StringComparer.Ordinal);

    public VectorIcon GetIcon(string name) =>
        FindIcon(name) ?? throw new KeyNotFoundException($"Unknown Fluent icon '{name}'.");

    public VectorIcon? FindIcon(string? name)
    {
        if (string.IsNullOrEmpty(name))
            return null;

        var font = name.EndsWith("_filled", StringComparison.Ordinal) ? Filled.Value : Regular.Value;
        if (!font.CodePoints.TryGetValue(name, out var codePoint))
            return null;

        var icon = Cache.GetOrAdd(name, key => font.Extract(key, codePoint));
        // A caller can edit its icon without changing the cached outline.
        return new VectorIcon { Name = name, Width = icon.Width, Height = icon.Height, PathData = icon.PathData };
    }
}
