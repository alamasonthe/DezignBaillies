using System.Windows;
using System.Windows.Controls;

namespace DezignBaillies.Views.DialogHost.Pages.Message;

public partial class MessagePage : UserControl
{
    public string AcceptText { get; set; }
    public bool CanCancel { get; set; }

    /// <summary>The Enter key cancels when the user can cancel.</summary>
    public bool IsAcceptDefault => !CanCancel;

    public MessagePage(string message, string acceptText, bool canCancel)
    {
        AcceptText = acceptText;
        CanCancel = canCancel;
        InitializeComponent();

        // The dialog moves the buttons out of this page.
        ((FrameworkElement)Resources["DialogActions"]).DataContext = this;
        MessageText.Text = message;
    }

    private void Accept_Click(object sender, RoutedEventArgs e)
    {
        Window.GetWindow(this).DialogResult = true;
    }
}
