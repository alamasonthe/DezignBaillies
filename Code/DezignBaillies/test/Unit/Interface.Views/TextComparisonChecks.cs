using System.Windows;
using System.Windows.Threading;
using DezignBaillies.Views.Controls;
using ICSharpCode.AvalonEdit;
using Xunit;

namespace Unit;

internal static class TextComparisonChecks
{
    internal static async Task CheckAsync()
    {
        // The width of each text, in characters: the other text has a shorter bar, no bar, or the same one.
        foreach (var (referenceWidth, comparedWidth) in new[] { (300, 100), (100, 300), (300, 5), (5, 300), (300, 300) })
        {
            var comparison = new TextComparison
            {
                Lines = Enumerable.Range(0, 200).Select(_ => ((string?)new string('a', referenceWidth), (string?)new string('b', comparedWidth), false)).ToList()
            };
            var window = new Window { Content = comparison, Width = 600, Height = 300, ShowInTaskbar = false, ShowActivated = false };
            window.Show();
            await Dispatcher.Yield(DispatcherPriority.Background);
            var reference = GetEditor(comparison, "ReferenceText");
            var compared = GetEditor(comparison, "ComparedText");
            var (wide, other) = referenceWidth >= comparedWidth ? (reference, compared) : (compared, reference);

            // The user drags the bar of the wider text to the right, then to its end, then back.
            foreach (var offset in new[] { 50.0, 400, 900, GetEnd(wide), 200, 0 })
                await CheckScrollAsync(wide, other, offset, 120);

            // The other text moves the wider one too, in both directions.
            foreach (var offset in new[] { GetEnd(other), GetEnd(other) / 2, 0 })
                await CheckScrollAsync(other, wide, offset, 240);
            window.Close();
        }

        await CheckLinesOfDifferentWidthsAsync();
    }

    // The editor only knows the width of the lines on the screen, so the end of a text changes when it scrolls down.
    private static async Task CheckLinesOfDifferentWidthsAsync()
    {
        var comparison = new TextComparison
        {
            Lines = Enumerable.Range(0, 200).Select(line => ((string?)new string('a', 300), (string?)new string('b', line < 100 ? 100 : 200), false)).ToList()
        };
        var window = new Window { Content = comparison, Width = 600, Height = 300, ShowInTaskbar = false, ShowActivated = false };
        window.Show();
        await Dispatcher.Yield(DispatcherPriority.Background);
        var (reference, compared) = (GetEditor(comparison, "ReferenceText"), GetEditor(comparison, "ComparedText"));
        await CheckScrollAsync(reference, compared, 900, 120);
        var end = GetEnd(compared);

        // The wheel moves the shorter text down, then up. The longer one keeps its place.
        foreach (var y in new[] { 2000.0, 120 })
        {
            compared.ScrollToVerticalOffset(y);
            await Dispatcher.Yield(DispatcherPriority.Background);
            Assert.Equal((900, y, y), (reference.HorizontalOffset, reference.VerticalOffset, compared.VerticalOffset));
            Assert.Equal(y == 2000 ? 900 : end, compared.HorizontalOffset);
        }
        window.Close();
    }

    private static async Task CheckScrollAsync(TextEditor source, TextEditor target, double x, double y)
    {
        source.ScrollToHorizontalOffset(x);
        source.ScrollToVerticalOffset(y);
        await Dispatcher.Yield(DispatcherPriority.Background);

        // A text stops at its own end.
        Assert.Equal((x, y), (source.HorizontalOffset, source.VerticalOffset));
        Assert.Equal((Math.Min(x, GetEnd(target)), y), (target.HorizontalOffset, target.VerticalOffset));
    }

    private static double GetEnd(TextEditor editor) => Math.Max(0, editor.ExtentWidth - editor.ViewportWidth);

    private static TextEditor GetEditor(TextComparison comparison, string name) =>
        PageElements.Find<TextEditor>(PageElements.Find<TextViewer>(comparison, name), "Editor");
}
