using System.Windows;
using System.Windows.Media;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Rendering;

namespace DezignBaillies.Views.Controls;

/// <summary>Marks some lines with a bar in the left margin and a background, so the color is not their only sign.</summary>
internal class LineMarker : AbstractMargin, IBackgroundRenderer
{
    /// <summary>Numbers of the lines that are different.</summary>
    internal ISet<int> ChangedLines { get; set; } = new HashSet<int>();

    /// <summary>Numbers of the empty lines that only exist in the other text.</summary>
    internal ISet<int> MissingLines { get; set; } = new HashSet<int>();

    public KnownLayer Layer => KnownLayer.Background;

    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        foreach (var (number, top, height) in GetLines(textView))
        {
            var area = new Rect(0, top, textView.ActualWidth, height);
            if (MissingLines.Contains(number))
            {
                drawingContext.PushOpacity(0.35);
                drawingContext.DrawRectangle((Brush)FindResource("App.Border"), null, area);
                drawingContext.Pop();
            }
            else if (ChangedLines.Contains(number))
            {
                drawingContext.DrawRectangle((Brush)FindResource("App.Selection"), null, area);
            }
        }
    }

    protected override Size MeasureOverride(Size availableSize) => new(5, 0);

    protected override void OnRender(DrawingContext drawingContext)
    {
        foreach (var (number, top, height) in GetLines(TextView))
        {
            if (ChangedLines.Contains(number))
                drawingContext.DrawRectangle((Brush)FindResource("App.Accent"), null, new Rect(0, top, 4, height));
        }
    }

    protected override void OnTextViewChanged(TextView oldTextView, TextView newTextView)
    {
        if (oldTextView is not null)
            oldTextView.VisualLinesChanged -= Redraw;
        base.OnTextViewChanged(oldTextView, newTextView);
        if (newTextView is not null)
            newTextView.VisualLinesChanged += Redraw;
    }

    private void Redraw(object? sender, EventArgs e) => InvalidateVisual();

    private static IEnumerable<(int Number, double Top, double Height)> GetLines(TextView? textView) => textView is { VisualLinesValid: true }
        ? textView.VisualLines.Select(line => (line.FirstDocumentLine.LineNumber, line.VisualTop - textView.VerticalOffset, line.Height))
        : [];
}
