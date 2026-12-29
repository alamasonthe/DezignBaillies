using System.Windows.Media;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Rendering;

namespace DezignBaillies.Views.Controls;

/// <summary>Color of a part of a text, always read from the current theme.</summary>
public class ThemeBrush(string resourceKey) : HighlightingBrush
{
    public string ResourceKey { get; set; } = resourceKey;

    public override Brush? GetBrush(ITextRunConstructionContext context) => context.TextView.TryFindResource(ResourceKey) as Brush;

    public override string ToString() => ResourceKey;
}
