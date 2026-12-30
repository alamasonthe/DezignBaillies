using System.Windows;
using System.Windows.Media;
using DezignBaillies.Contracts.Contributions;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;

namespace DezignBaillies.Views.Controls;

/// <summary>Draws a wavy line under the words that a module does not understand.</summary>
internal class ErrorMarker : IBackgroundRenderer
{
    private TextView _view;

    internal ErrorMarker(TextView view)
    {
        _view = view;
        view.BackgroundRenderers.Add(this);
    }

    internal IList<ISqlError> Errors { get; set; } = [];

    public KnownLayer Layer => KnownLayer.Selection;

    internal ISqlError? Find(int offset) => Errors.FirstOrDefault(error => GetArea(error) is var area && offset >= area.Offset && offset <= area.EndOffset);

    /// <summary>The word where the error starts, or the last character when the text ends too early.</summary>
    internal ISegment GetArea(ISqlError error)
    {
        var document = _view.Document;
        var line = document.GetLineByNumber(Math.Clamp(error.Line, 1, document.LineCount));
        var start = Math.Min(line.Offset + Math.Max(error.Column - 1, 0), line.EndOffset);
        var end = start;
        while (end < line.EndOffset && char.IsLetterOrDigit(document.GetCharAt(end)))
            end++;
        if (end == start && end < line.EndOffset)
            end++;
        if (end == start && start > line.Offset)
            start--;
        return new TextSegment { StartOffset = start, EndOffset = end };
    }

    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        if (Errors.Count == 0 || !textView.VisualLinesValid || textView.VisualLines.Count == 0)
            return;

        var (first, last) = (textView.VisualLines[0].FirstDocumentLine.LineNumber, textView.VisualLines[^1].LastDocumentLine.LineNumber);
        var pen = new Pen((Brush)textView.FindResource("App.Danger"), 1);
        foreach (var error in Errors.Where(error => error.Line >= first && error.Line <= last))
        {
            foreach (var area in BackgroundGeometryBuilder.GetRectsForSegment(textView, GetArea(error)))
                drawingContext.DrawGeometry(null, pen, CreateWave(area));
        }
    }

    private static StreamGeometry CreateWave(Rect area)
    {
        var geometry = new StreamGeometry();
        using var context = geometry.Open();
        context.BeginFigure(new Point(area.Left, area.Bottom - 1), false, false);
        var isUp = true;
        for (var x = area.Left + 2; x <= area.Right + 2; x += 2, isUp = !isUp)
            context.LineTo(new Point(x, area.Bottom - (isUp ? 3 : 1)), true, false);
        return geometry;
    }
}
