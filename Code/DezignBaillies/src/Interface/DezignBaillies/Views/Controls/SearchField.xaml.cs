using System.Windows;
using System.Windows.Controls;

namespace DezignBaillies.Views.Controls;

public partial class SearchField : UserControl
{
    public static DependencyProperty TextProperty { get; set; } = DependencyProperty.Register(nameof(Text), typeof(string),
        typeof(SearchField), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            (sender, _) => ((SearchField)sender).FollowText()));

    public static DependencyProperty LabelProperty { get; set; } =
        DependencyProperty.Register(nameof(Label), typeof(string), typeof(SearchField), new PropertyMetadata(""));

    public event Action? TextChanged;

    public SearchField()
    {
        InitializeComponent();
    }

    private void FollowText()
    {
        Hint.Visibility = Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        TextChanged?.Invoke();
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>What the field searches. It is shown while the field is empty.</summary>
    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }
}
