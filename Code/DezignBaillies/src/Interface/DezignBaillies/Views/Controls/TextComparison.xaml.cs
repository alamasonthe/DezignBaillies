using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Views.Controls;

/// <summary>Shows two versions of a text side by side. They scroll together and their different lines are marked.</summary>
public partial class TextComparison : UserControl
{
    public static DependencyProperty LinesProperty { get; set; } = DependencyProperty.Register(nameof(Lines),
        typeof(IList<(string? ReferenceLine, string? ComparedLine, bool IsDifferent)>), typeof(TextComparison),
        new PropertyMetadata(null, (sender, _) => ((TextComparison)sender).ShowLines()));

    public static DependencyProperty SyntaxProperty { get; set; } =
        DependencyProperty.Register(nameof(Syntax), typeof(ISqlSyntax), typeof(TextComparison));

    public static DependencyProperty ReferenceNameProperty { get; set; } =
        DependencyProperty.Register(nameof(ReferenceName), typeof(string), typeof(TextComparison), new PropertyMetadata(""));

    public static DependencyProperty ComparedNameProperty { get; set; } =
        DependencyProperty.Register(nameof(ComparedName), typeof(string), typeof(TextComparison), new PropertyMetadata(""));

    private bool _isScrolling;

    public TextComparison()
    {
        InitializeComponent();
        ReferenceText.Scrolled += () => Follow(ReferenceText, ComparedText);
        ComparedText.Scrolled += () => Follow(ComparedText, ReferenceText);
    }

    /// <summary>The lines of both texts, or null without text.</summary>
    public IList<(string? ReferenceLine, string? ComparedLine, bool IsDifferent)>? Lines
    {
        get => (IList<(string?, string?, bool)>?)GetValue(LinesProperty);
        set => SetValue(LinesProperty, value);
    }

    public ISqlSyntax? Syntax
    {
        get => (ISqlSyntax?)GetValue(SyntaxProperty);
        set => SetValue(SyntaxProperty, value);
    }

    public string ReferenceName
    {
        get => (string)GetValue(ReferenceNameProperty);
        set => SetValue(ReferenceNameProperty, value);
    }

    public string ComparedName
    {
        get => (string)GetValue(ComparedNameProperty);
        set => SetValue(ComparedNameProperty, value);
    }

    private void ShowLines()
    {
        var lines = Lines ?? [];
        ReferenceText.ShowLines(lines.Select(line => (line.ReferenceLine, line.IsDifferent)).ToList());
        ComparedText.ShowLines(lines.Select(line => (line.ComparedLine, line.IsDifferent)).ToList());

        // The first change of a long text may be far away. The place is known only after the layout.
        var first = lines.TakeWhile(line => !line.IsDifferent).Count();
        if (first < lines.Count)
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => ReferenceText.ScrollToLine(first + 1));
    }

    private void Follow(TextViewer source, TextViewer target)
    {
        if (_isScrolling)
            return;

        _isScrolling = true;
        target.ScrollLike(source);
        _isScrolling = false;
    }
}
