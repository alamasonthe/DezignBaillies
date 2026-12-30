using System.Windows;

namespace DezignBaillies.Views.DialogHost;

internal static class DialogOwner
{
    /// <summary>Finds the window below a new dialog: the main window, or the dialog that the user may have opened in the meantime.</summary>
    internal static Window Find()
    {
        var window = System.Windows.Application.Current.MainWindow!;
        while (window.OwnedWindows.OfType<ModalDialog>().LastOrDefault() is { } dialog)
            window = dialog;

        return window;
    }
}
