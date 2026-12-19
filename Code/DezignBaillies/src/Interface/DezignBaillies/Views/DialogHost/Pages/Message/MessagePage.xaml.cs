using System.Windows;
using System.Windows.Controls;

namespace DezignBaillies.Views.DialogHost.Pages.Message;

public partial class MessagePage : UserControl
{
    public MessagePage(string message)
    {
        InitializeComponent();
        MessageText.Text = message;
    }

    private void Accept_Click(object sender, RoutedEventArgs e)
    {
        Window.GetWindow(this).DialogResult = true;
    }
}
