using System.Windows;
using System.Windows.Controls;
using DezignBaillies.Dtos;
using DezignBaillies.Services;
using DesignSystem.Themes;

namespace DezignBaillies.Views.DialogHost.Pages.Settings;

public partial class SettingsPage : UserControl
{
    private UserPreferencesService _preferences;
    private IMessageDialog _messages;
    private IFileDialog _files;
    private EditedPreferenceDto _databasePath = null!;
    private EditedPreferenceDto _theme = null!;
    private EditedPreferenceDto _diagramEngine = null!;

    private FrameworkElement Actions { get; set; }
    public bool DiagramEngineChanged { get; set; }

    public SettingsPage(UserPreferencesService preferences, IMessageDialog messages, IFileDialog files)
    {
        _messages = messages;
        _files = files;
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
                _messages.ShowError("Settings", "The settings could not be loaded.");
                dialog.Close();
            }
        }
    }

    #region Settings loading and saving

    private async Task LoadSettingsAsync()
    {
        _databasePath = await _preferences.LoadDatabasePathAsync();
        _theme = await _preferences.LoadThemeAsync();
        _diagramEngine = await _preferences.LoadDiagramEngineAsync();
        var engines = _preferences.GetDiagramEngines();
        DiagramEngineSelector.ItemsSource = engines;
        DiagramEngineSelector.IsEnabled = engines.Count > 0;
        DiagramEngineSelector.SelectedValue = engines.ContainsKey(_diagramEngine.Value)
            ? _diagramEngine.Value : engines.Keys.FirstOrDefault();
        DatabaseLocation.Text = _databasePath.Value;
        ThemeSelector.SelectedValue = _theme.Value;
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        var dialog = Window.GetWindow(this);
        _databasePath.Value = DatabaseLocation.Text.Trim();
        _theme.Value = (string)ThemeSelector.SelectedValue;
        if (DiagramEngineSelector.SelectedValue is string format)
            _diagramEngine.Value = format;
        DiagramEngineChanged = _diagramEngine.Value != _diagramEngine.InitialValue;
        if (_databasePath.Value != _databasePath.InitialValue && !ValidateDatabasePath(_databasePath.Value))
            return;

        IsEnabled = Actions.IsEnabled = false;
        EditedPreferenceDto? failed;
        try
        {
            failed = await _preferences.SaveChangesAsync([_databasePath, _theme, _diagramEngine]);
        }
        catch (Exception error) when (UserPreferencesService.IsStorageError(error))
        {
            if (dialog.IsVisible)
                _messages.ShowError("Settings", "Could not finish saving or applying the settings. Earlier changes were kept.");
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
            _messages.ShowError("Settings", $"Could not save '{failed.Key}'. Earlier changes were kept.");
    }

    #endregion

    #region Database path

    private void BrowseForDatabaseFile_Click(object sender, RoutedEventArgs e)
    {
        var path = _files.ChooseDatabaseFile(DatabaseLocation.Text, _preferences.FindDatabaseFolder(DatabaseLocation.Text));
        if (path is not null)
            DatabaseLocation.Text = path;
    }

    private bool ValidateDatabasePath(string value)
    {
        if (_preferences.IsValidDatabasePath(value))
            return true;

        _messages.ShowWarning("Database location", "Enter a full file path in an existing folder.");
        DatabaseLocation.Focus();
        return false;
    }

    #endregion
}
