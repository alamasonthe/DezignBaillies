using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace DezignBaillies.Views.Controls;

/// <summary>Shows a text with its line numbers. The user can select and copy it, but not change it.</summary>
public partial class TextViewer : UserControl
{
    public static DependencyProperty TextProperty { get; set; } = DependencyProperty.Register(nameof(Text), typeof(string),
        typeof(TextViewer), new PropertyMetadata("", (sender, e) => ((TextViewer)sender).ShowText((string?)e.NewValue)));

    public TextViewer()
    {
        InitializeComponent();

        // An address in the text must not open a browser.
        Editor.Options.EnableHyperlinks = false;
        Editor.Options.EnableEmailHyperlinks = false;
        Editor.TextArea.TextView.Margin = new Thickness(6, 0, 0, 0);
        Editor.TextArea.SetBinding(AutomationProperties.NameProperty,
            new System.Windows.Data.Binding { Source = this, Path = new PropertyPath(AutomationProperties.NameProperty) });
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    private void ShowText(string? text)
    {
        Editor.Text = text ?? "";
        Editor.ScrollToHome();
    }
}
