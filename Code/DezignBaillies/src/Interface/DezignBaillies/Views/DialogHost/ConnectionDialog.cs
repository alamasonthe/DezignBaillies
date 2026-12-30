using System.Windows;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.ViewModels.Databases;
using DezignBaillies.Views.PageHost;

namespace DezignBaillies.Views.DialogHost;

public class ConnectionDialog : IConnectionDialog
{
    public bool Show(string title, IConnectionPage page, DisplaySettingsViewModel display)
    {
        var dialog = new ModalDialog(title, (FrameworkElement)page, "ic_fluent_database_24_regular")
        {
            Owner = DialogOwner.Find(),
            Width = 560,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            Footer = display.HasChoice ? new DisplaySettingsPanel(display) : null
        };
        return dialog.ShowDialog() == true;
    }
}
