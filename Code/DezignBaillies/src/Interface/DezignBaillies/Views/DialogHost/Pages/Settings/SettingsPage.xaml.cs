using System.Windows;
using System.Windows.Controls;
using DezignBaillies.Dtos;
using DezignBaillies.Services;
using DesignSystem.Themes;

namespace DezignBaillies.Views.DialogHost.Pages.Settings;

public partial class SettingsPage : UserControl
{
    private UserPreferencesService _preferences;
    private EditedPreferenceDto _databasePath = null!;
    private EditedPreferenceDto _theme = null!;

    private FrameworkElement Actions { get; set; }

    public SettingsPage(UserPreferencesService preferences)
    {
        _preferences = preferences;
        InitializeComponent();
        ThemeSelector.ItemsSource = ThemeCatalog.Themes;
        Actions = (FrameworkElement)Resources["DialogActions"];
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
        catch (Exception error) when (UserPreferencesService.IsStorageError(error))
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
        _databasePath = await _preferences.LoadDatabasePathAsync();
        _theme = await _preferences.LoadThemeAsync();
        DatabaseLocation.Text = _databasePath.Value;
        ThemeSelector.SelectedValue = _theme.Value;
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        var dialog = Window.GetWindow(this);
        _databasePath.Value = DatabaseLocation.Text.Trim();
        _theme.Value = (string)ThemeSelector.SelectedValue;
        if (_databasePath.Value != _databasePath.InitialValue && !ValidateDatabasePath(_databasePath.Value))
            return;

        IsEnabled = Actions.IsEnabled = false;
        EditedPreferenceDto? failed;
        try
        {
            failed = await _preferences.SaveChangesAsync([_databasePath, _theme]);
        }
        catch (Exception error) when (UserPreferencesService.IsStorageError(error))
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

        if (failed is null)
            dialog.DialogResult = true;
        else
            DialogService.ShowMessage(dialog, "Settings", $"Could not save '{failed.Key}'. Earlier changes were kept.",
                "ic_fluent_error_circle_24_regular", "App.Danger");
    }

    #endregion

    #region Database path

    private void BrowseForDatabaseFile_Click(object sender, RoutedEventArgs e)
    {
        var path = FilePathService.BrowseDatabase(Window.GetWindow(this), DatabaseLocation.Text);
        if (path is not null)
            DatabaseLocation.Text = path;
    }

    private bool ValidateDatabasePath(string value)
    {
        if (FilePathService.IsValidDatabase(value))
            return true;

        DialogService.ShowMessage(Window.GetWindow(this), "Database location", "Enter a full file path in an existing folder.",
            "ic_fluent_warning_24_regular", "App.StatusWarning");
        DatabaseLocation.Focus();
        return false;
    }

    #endregion
}
