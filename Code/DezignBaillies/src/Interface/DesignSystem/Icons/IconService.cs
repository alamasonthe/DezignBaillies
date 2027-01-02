using System.Collections.Concurrent;

namespace DesignSystem.Icons;

public class IconService : IIconService
{
    private static Lazy<FluentFont> _regular = new(() => new FluentFont("Regular"));
    private static Lazy<FluentFont> _filled = new(() => new FluentFont("Filled"));
    private static ConcurrentDictionary<string, VectorIcon> _cache = new(StringComparer.Ordinal);

    public VectorIcon GetIcon(string name) =>
        FindIcon(name) ?? throw new KeyNotFoundException($"Unknown Fluent icon '{name}'.");

    public VectorIcon? FindIcon(string? name)
    {
        if (string.IsNullOrEmpty(name))
            return null;

        var font = name.EndsWith("_filled", StringComparison.Ordinal) ? _filled.Value : _regular.Value;
        if (!font.CodePoints.TryGetValue(name, out var codePoint))
            return null;

        var icon = _cache.GetOrAdd(name, key => font.Extract(key, codePoint));
        // A caller can edit its icon without changing the cached outline.
        return new VectorIcon { Name = name, Width = icon.Width, Height = icon.Height, PathData = icon.PathData };
    }
}
