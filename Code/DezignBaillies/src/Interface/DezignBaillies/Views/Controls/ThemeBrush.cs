using System.Windows.Media;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Rendering;

namespace DezignBaillies.Views.Controls;

/// <summary>Color of a part of a text, always read from the current theme.</summary>
public class ThemeBrush(string resourceKey) : HighlightingBrush
{
    public string ResourceKey { get; set; } = resourceKey;

    /// <param name="context">Null when the selected text is copied or dragged. It then goes without its colors, because those of a dark theme are hard to read on a white page.</param>
    public override Brush? GetBrush(ITextRunConstructionContext? context) => context?.TextView.TryFindResource(ResourceKey) as Brush;

    public override string ToString() => ResourceKey;
}
