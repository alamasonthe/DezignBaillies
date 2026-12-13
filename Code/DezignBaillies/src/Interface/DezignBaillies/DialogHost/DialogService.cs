using System.Windows;
using DezignBaillies.DialogHost.Pages.Message;

namespace DezignBaillies.DialogHost;

public static class DialogService
{
    public static void ShowMessage(Window owner, string title, string message,
        string? iconName = null, string? titleBrushKey = null)
    {
        var page = new MessagePage(message, iconName);
        var dialog = new ModalDialog(title, page, page.Actions, page.IconName, titleBrushKey)
        {
            Owner = owner,
            Width = 440,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize
        };
        dialog.ShowDialog();
    }
}
