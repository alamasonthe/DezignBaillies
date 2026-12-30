using System.IO;
using System.Windows;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Services;
using DezignBaillies.ViewModels.Databases;
using DezignBaillies.Views.DialogHost.Pages.Message;
using DezignBaillies.Views.PageHost;
using Microsoft.Win32;

namespace DezignBaillies.Views.DialogHost;

/// <summary>Shows the dialogs above the main window, or above the dialog that the user may have opened in the meantime.</summary>
public class WindowDialogs : IDialogService, IConnectionDialog
{
    private static Window FrontWindow
    {
        get
        {
            var window = System.Windows.Application.Current.MainWindow!;
            while (window.OwnedWindows.OfType<ModalDialog>().LastOrDefault() is { } dialog)
                window = dialog;

            return window;
        }
    }

    #region Messages

    public void ShowMessage(string title, string message) => ShowPage(title, new MessagePage(message, "OK", false), null, null);

    public void ShowWarning(string title, string message) =>
        ShowPage(title, new MessagePage(message, "OK", false), "ic_fluent_warning_24_regular", "App.StatusWarning");

    public void ShowError(string title, string message) =>
        ShowPage(title, new MessagePage(message, "OK", false), "ic_fluent_error_circle_24_regular", "App.Danger");

    public bool Confirm(string title, string message, string acceptText) =>
        ShowPage(title, new MessagePage(message, acceptText, true), "ic_fluent_question_circle_24_regular", null);

    private static bool ShowPage(string title, MessagePage page, string? iconName, string? titleBrushKey)
    {
        var dialog = new ModalDialog(title, page, iconName, titleBrushKey)
        {
            Owner = FrontWindow,
            Width = 440,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize
        };
        return dialog.ShowDialog() == true;
    }

    #endregion

    #region Files

    public string? ChooseFileToSave(string title, string filter, string name, string extension)
    {
        var picker = new SaveFileDialog
        {
            Title = title,
            Filter = filter,
            DefaultExt = extension,
            FileName = name
        };
        return picker.ShowDialog(FrontWindow) == true ? picker.FileName : null;
    }

    public string? ChooseDatabaseFile(string path)
    {
        path = Environment.ExpandEnvironmentVariables(path.Trim());
        var directory = Path.GetDirectoryName(path);
        var picker = new OpenFileDialog
        {
            Title = "Choose database location",
            Filter = "Database files (*.db)|*.db|All files (*.*)|*.*",
            DefaultExt = ".db",
            CheckFileExists = false,
            FileName = Path.GetFileName(path)
        };
        if (Directory.Exists(directory))
            picker.InitialDirectory = directory;

        return picker.ShowDialog(FrontWindow) == true ? picker.FileName : null;
    }

    #endregion

    public bool Show(string title, IConnectionPage page, DisplaySettingsViewModel display)
    {
        var dialog = new ModalDialog(title, (FrameworkElement)page, "ic_fluent_database_24_regular")
        {
            Owner = FrontWindow,
            Width = 560,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            Footer = display.HasChoice ? new DisplaySettingsPanel(display) : null
        };
        return dialog.ShowDialog() == true;
    }
}
