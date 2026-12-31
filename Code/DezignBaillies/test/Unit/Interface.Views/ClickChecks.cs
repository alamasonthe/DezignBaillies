using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Xunit;

namespace Unit;

/// <summary>Finds what the mouse would touch, without the mouse. Something invisible over a button takes its clicks.</summary>
internal static class ClickChecks
{
    /// <summary>Checks the whole surface of every visible button: its text, its edges and its corners.</summary>
    /// <returns>The names of the checked buttons.</returns>
    internal static IList<string> CheckButtons(FrameworkElement root)
    {
        root.UpdateLayout();
        var (names, errors) = (new List<string>(), new List<string>());
        foreach (var button in Find(root).Where(button => button is { IsVisible: true, IsEnabled: true, IsHitTestVisible: true }))
        {
            var name = button.Name.Length > 0 ? button.Name : $"{button.Content}";
            names.Add(name);

            // The corners are round.
            var (left, right, top, bottom) = (3.0, button.ActualWidth - 3, 3.0, button.ActualHeight - 3);
            var (middle, center) = (button.ActualWidth / 2, button.ActualHeight / 2);
            foreach (var x in new[] { left, button.ActualWidth / 4, middle, button.ActualWidth * 3 / 4, right })
            {
                foreach (var y in new[] { top, center, bottom })
                {
                    if (IsShown(button, new Point(x, y)) && !IsTouched(root, button, new Point(x, y)))
                        errors.Add($"{name} at {x:0};{y:0}: {root.InputHitTest(button.TranslatePoint(new Point(x, y), root))}");
                }
            }
        }
        Assert.True(errors.Count == 0, string.Join('\n', errors));
        return names;
    }

    // Another button of the same row, for example its check box, is not in the way.
    private static bool IsTouched(FrameworkElement root, ButtonBase button, Point point)
    {
        var touched = GetParents(root.InputHitTest(button.TranslatePoint(point, root)) as DependencyObject).OfType<ButtonBase>().FirstOrDefault();
        return touched == button || (touched is not null && GetRow(touched) is { } row && row == GetRow(button));
    }

    private static ListBoxItem? GetRow(DependencyObject element) => GetParents(element).OfType<ListBoxItem>().FirstOrDefault();

    // A list may hide a part of its rows.
    private static bool IsShown(ButtonBase button, Point point) => GetParents(button).OfType<ScrollViewer>()
        .All(viewer => new Rect(0, 0, viewer.ActualWidth, viewer.ActualHeight).Contains(button.TranslatePoint(point, viewer)));

    private static IEnumerable<DependencyObject> GetParents(DependencyObject? element)
    {
        for (; element is not null; element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element))
            yield return element;
    }

    // The arrow of a choice list belongs to its template, and a check box is smaller than its place.
    private static bool IsChecked(DependencyObject element) => element is Button or RadioButton || (element is ToggleButton { TemplatedParent: null } and not CheckBox);

    private static IEnumerable<ButtonBase> Find(DependencyObject parent) => Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(parent))
        .Select(index => VisualTreeHelper.GetChild(parent, index))
        .SelectMany(child => IsChecked(child) ? [(ButtonBase)child] : Find(child));
}
