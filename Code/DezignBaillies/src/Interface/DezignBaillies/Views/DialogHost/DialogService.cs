using System.Windows;
using DezignBaillies.Views.DialogHost.Pages.Message;

namespace DezignBaillies.Views.DialogHost;

public static class DialogService
{
    public static void ShowMessage(Window owner, string title, string message,
        string? iconName = null, string? titleBrushKey = null)
    {
        var page = new MessagePage(message);
        var dialog = new ModalDialog(title, page, iconName, titleBrushKey)
        {
            Owner = owner,
            Width = 440,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize
        };
        dialog.ShowDialog();
    }
}
