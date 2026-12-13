using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using DezignBaillies.Contracts.Interfaces;
using Microsoft.Win32;
using Theming.Services;

namespace DezignBaillies.DialogHost.Pages.Settings;

public partial class SettingsPage : UserControl
{
    private ISettingsService _settingsService;
    private IList<Setting> _settings;

    public FrameworkElement Actions { get; set; }

    public SettingsPage(ISettingsService settingsService)
    {
        _settingsService = settingsService;
        InitializeComponent();
        Actions = (FrameworkElement)Resources["SettingsActions"];
        _settings =
        [
            new Setting
            {
                Key = "DatabasePath",
                ReadValue = () => DatabaseLocation.Text.Trim(),
                WriteValue = value => DatabaseLocation.Text = value,
                Validate = ValidateDatabasePath
            },
            new Setting
            {
                Key = "Theme",
                DefaultValue = ThemeService.CurrentTheme ?? "Dark",
                ReadValue = () => (string)ThemeSelector.SelectedValue,
                WriteValue = value => ThemeSelector.SelectedValue =
                    value is "Light" or "Dark" or "HighContrast" ? value : "Dark",
                Apply = ThemeService.ApplyTheme
            }
        ];
        Loaded += SettingsPage_Loaded;
    }

    private async void SettingsPage_Loaded(object sender, RoutedEventArgs e)
    {
        Loaded -= SettingsPage_Loaded;
        var dialog = Window.GetWindow(this);
        IsEnabled = Actions.IsEnabled = false;
        try
        {
            await LoadSettingsAsync();
            IsEnabled = Actions.IsEnabled = true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            if (dialog.IsVisible)
            {
                DialogService.ShowMessage(dialog, "Settings", "The settings could not be loaded.",
                    "ic_fluent_error_circle_24_regular", "App.Danger");
                dialog.Close();
            }
        }
    }

    #region Settings loading and saving

    private async Task LoadSettingsAsync()
    {
        foreach (var setting in _settings)
        {
            var value = await _settingsService.GetSetting(setting.Key) ?? setting.DefaultValue;
            setting.WriteValue(value);
            setting.InitialValue = setting.ReadValue();
        }
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        var dialog = Window.GetWindow(this);
        var changes = _settings
            .Select(setting => (Setting: setting, Value: setting.ReadValue()))
            .Where(change => change.Value != change.Setting.InitialValue)
            .ToList();

        if (changes.Any(change => change.Setting.Validate?.Invoke(change.Value) == false))
            return;

        IsEnabled = Actions.IsEnabled = false;
        var savedCount = 0;
        try
        {
            foreach (var (setting, value) in changes)
            {
                if (!await _settingsService.SaveSetting(setting.Key, value))
                    break;

                setting.InitialValue = value;
                savedCount++;
                setting.Apply?.Invoke(value);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            if (dialog.IsVisible)
                DialogService.ShowMessage(dialog, "Settings", "Could not finish saving or applying the settings. Earlier changes were kept.",
                    "ic_fluent_error_circle_24_regular", "App.Danger");
            return;
        }
        finally
        {
            IsEnabled = Actions.IsEnabled = true;
        }

        if (!dialog.IsVisible)
            return;

        if (savedCount == changes.Count)
            dialog.DialogResult = true;
        else
            DialogService.ShowMessage(dialog, "Settings", $"Could not save '{changes[savedCount].Setting.Key}'. Earlier changes were kept.",
                "ic_fluent_error_circle_24_regular", "App.Danger");
    }

    #endregion

    #region Database path

    private void BrowseForDatabaseFile_Click(object sender, RoutedEventArgs e)
    {
        var path = Environment.ExpandEnvironmentVariables(DatabaseLocation.Text.Trim());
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

        if (picker.ShowDialog(Window.GetWindow(this)) == true)
            DatabaseLocation.Text = picker.FileName;
    }

    private static bool IsValidDatabasePath(string value)
    {
        var path = Environment.ExpandEnvironmentVariables(value);
        var fileName = Path.GetFileName(path);
        return Path.IsPathFullyQualified(path) && fileName.Length > 0 &&
               fileName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
               !Directory.Exists(path) && Directory.Exists(Path.GetDirectoryName(path));
    }

    private bool ValidateDatabasePath(string value)
    {
        if (IsValidDatabasePath(value))
            return true;

        DialogService.ShowMessage(Window.GetWindow(this), "Database location", "Enter a full file path in an existing folder.",
            "ic_fluent_warning_24_regular", "App.StatusWarning");
        DatabaseLocation.Focus();
        return false;
    }

    #endregion
}
