using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Views.Controls;

/// <summary>Shows a text with its line numbers. The user can select and copy it, but only an editor can change it.</summary>
public partial class TextViewer : UserControl
{
    public static DependencyProperty TextProperty { get; set; } = DependencyProperty.Register(nameof(Text), typeof(string),
        typeof(TextViewer), new PropertyMetadata("", (sender, e) => ((TextViewer)sender).ShowText((string?)e.NewValue)));

    public static DependencyProperty SyntaxProperty { get; set; } = DependencyProperty.Register(nameof(Syntax), typeof(ISqlSyntax),
        typeof(TextViewer), new PropertyMetadata(null, (sender, e) => ((TextViewer)sender).ShowColors((ISqlSyntax?)e.NewValue)));

    private LineMarker? _marker;

    public TextViewer() : this(true)
    {
    }

    protected TextViewer(bool isReadOnly)
    {
        InitializeComponent();
        Editor.IsReadOnly = isReadOnly;

        // An address in the text must not open a browser.
        Editor.Options.EnableHyperlinks = false;
        Editor.Options.EnableEmailHyperlinks = false;

        // The Tab key always goes to the next control, so the keyboard can leave the text.
        var keys = Editor.TextArea.DefaultInputHandler.Editing.InputBindings;
        foreach (var binding in keys.OfType<KeyBinding>().Where(binding => binding.Key == Key.Tab).ToList())
            keys.Remove(binding);

        // This event comes after the layout: the text is already at its new place, and its size is known.
        Editor.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, change) => Scrolled?.Invoke(change)));
        Editor.TextArea.TextView.Margin = new Thickness(6, 0, 0, 0);
        Editor.TextArea.SetBinding(AutomationProperties.NameProperty,
            new System.Windows.Data.Binding { Source = this, Path = new PropertyPath(AutomationProperties.NameProperty) });
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>The SQL dialect of the text, or null to show it without colors.</summary>
    public ISqlSyntax? Syntax
    {
        get => (ISqlSyntax?)GetValue(SyntaxProperty);
        set => SetValue(SyntaxProperty, value);
    }

    /// <summary>Shows a text beside another one. The line numbers would be wrong, because empty lines keep both texts at the same height.</summary>
    /// <param name="lines">A null line only exists in the other text.</param>
    internal void ShowLines(IList<(string? Line, bool IsDifferent)> lines)
    {
        Editor.ShowLineNumbers = false;
        if (_marker is null)
        {
            _marker = new LineMarker();
            Editor.TextArea.LeftMargins.Add(_marker);
            Editor.TextArea.TextView.BackgroundRenderers.Add(_marker);
        }

        var numbers = lines.Select((item, index) => (item.Line, item.IsDifferent, Number: index + 1)).ToList();
        _marker.MissingLines = numbers.Where(item => item.Line is null).Select(item => item.Number).ToHashSet();
        _marker.ChangedLines = numbers.Where(item => item.IsDifferent && item.Line is not null).Select(item => item.Number).ToHashSet();
        Text = string.Join('\n', lines.Select(item => item.Line));
        Editor.TextArea.TextView.InvalidateLayer(_marker.Layer);
        _marker.InvalidateVisual();
    }

    internal event Action<ScrollChangedEventArgs>? Scrolled;

    /// <summary>Goes to the same place as another viewer that has just moved, or to the end of this text when it is shorter.</summary>
    internal void Follow(TextViewer other, ScrollChangedEventArgs change)
    {
        var (editor, moved) = (Editor, other.Editor);
        if (change.HorizontalChange != 0 && !IsFollowing(moved.HorizontalOffset, editor.HorizontalOffset, moved.ExtentWidth - moved.ViewportWidth))
            editor.ScrollToHorizontalOffset(moved.HorizontalOffset);

        // The editor only knows the width of the lines on the screen: a longer line lets the shorter text go further.
        if (change.HorizontalChange == 0 && change.ExtentWidthChange > 0 && moved.HorizontalOffset < editor.HorizontalOffset)
            moved.ScrollToHorizontalOffset(editor.HorizontalOffset);

        if (change.VerticalChange != 0 && !IsFollowing(moved.VerticalOffset, editor.VerticalOffset, moved.ExtentHeight - moved.ViewportHeight))
            editor.ScrollToVerticalOffset(moved.VerticalOffset);
    }

    // The other viewer moved only to follow this one, maybe as far as its own end. This one must not follow it back.
    private static bool IsFollowing(double offset, double followed, double end) =>
        Math.Abs(offset - Math.Min(followed, Math.Max(0, end))) < 1;

    /// <summary>Shows a line with some of the previous ones.</summary>
    internal void ScrollToLine(int number) =>
        Editor.ScrollToVerticalOffset(Math.Max(0, number - 4) * Editor.TextArea.TextView.DefaultLineHeight);

    private void ShowColors(ISqlSyntax? syntax) =>
        Editor.SyntaxHighlighting = syntax is null ? null : new SqlHighlighting(syntax);

    private void ShowText(string? text)
    {
        // The user has just typed it.
        if (Editor.Text == (text ?? ""))
            return;

        Editor.Text = text ?? "";
        Editor.ScrollToHome();
    }
}
