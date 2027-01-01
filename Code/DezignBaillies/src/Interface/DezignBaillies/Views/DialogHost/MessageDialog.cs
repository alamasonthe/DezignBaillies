using System.Windows;
using DezignBaillies.Services;
using DezignBaillies.Views.DialogHost.Pages.Message;

namespace DezignBaillies.Views.DialogHost;

public class MessageDialog : IMessageDialog
{
    public void ShowMessage(string title, string message) => ShowPage(title, new MessagePage(message, "OK", false));

    public void ShowWarning(string title, string message) =>
        ShowPage(title, new MessagePage(message, "OK", false), "ic_fluent_warning_24_regular", iconStyleKey: "Icon.Warning");

    public void ShowError(string title, string message) =>
        ShowPage(title, new MessagePage(message, "OK", false), "ic_fluent_error_circle_24_regular", titleStyleKey: "Text.Error");

    public bool Confirm(string title, string message, string acceptText) =>
        ShowPage(title, new MessagePage(message, acceptText, true), "ic_fluent_question_circle_24_regular");

    private static bool ShowPage(string title, MessagePage page, string? iconName = null, string? iconStyleKey = null, string? titleStyleKey = null)
    {
        var dialog = new ModalDialog(title, page, iconName, iconStyleKey, titleStyleKey)
        {
            Owner = DialogOwner.Find(),
            Width = 440,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize
        };
        return dialog.ShowDialog() == true;
    }
}
