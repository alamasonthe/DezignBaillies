using System.Windows;
using DezignBaillies.Views.DialogHost.Pages.Message;

namespace DezignBaillies.Views.DialogHost;

public static class DialogService
{
    /// <summary>Returns the dialog currently in front of a window, or the window itself.</summary>
    private static Window GetFrontWindow(Window window)
    {
        while (window.OwnedWindows.OfType<ModalDialog>().LastOrDefault() is { } dialog)
            window = dialog;

        return window;
    }

    /// <summary>Shows an error above the dialog that the user may have opened in the meantime.</summary>
    public static void ShowError(Window window, string title, string message) =>
        ShowMessage(GetFrontWindow(window), title, message, "ic_fluent_error_circle_24_regular", "App.Danger");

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
