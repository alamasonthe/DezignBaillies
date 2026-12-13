using System.Windows;
using System.Windows.Controls;

namespace DezignBaillies.DialogHost.Pages.Message;

public partial class MessagePage : UserControl
{
    public FrameworkElement Actions { get; set; }

    public string? IconName { get; set; }

    public MessagePage(string message, string? iconName = null)
    {
        InitializeComponent();
        IconName = iconName;
        Actions = (FrameworkElement)Resources["MessageActions"];
        MessageText.Text = message;
    }

    private void Accept_Click(object sender, RoutedEventArgs e)
    {
        Window.GetWindow(this).DialogResult = true;
    }
}
