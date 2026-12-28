using System.Windows;
using DezignBaillies.Adapters;
using DezignBaillies.Views.DialogHost;
using DezignBaillies.Views.PageHost;
using DezignBaillies.Views.DialogHost.Pages.Settings;
using DezignBaillies.Views.DialogHost.Pages.Modules;
using DesignSystem.Themes;
using DezignBaillies.Theming.Services;

namespace DezignBaillies.Views
{
    public partial class MainWindow : Window
    {
        private SettingsAdapter _settings;

        private ModulesAdapter _modules;

        public MainWindow(SettingsAdapter settings, ConnectionsAdapter connections, DatabasesAdapter databases,
            AnalysisAdapter analysis, DiagramAdapter diagrams, ModulesAdapter modules)
        {
            _modules = modules;
            _settings = settings;
            InitializeComponent();
            Welcome.Connections = connections;
            Welcome.Databases = databases;
            Welcome.Analysis = analysis;
            Welcome.Diagrams = diagrams;
            analysis.StatusChanged += status => StatusText.Text = status;
            diagrams.StatusChanged += status => StatusText.Text = status;
            Welcome.DiagramOpened += ShowDiagram;
            ThemeService.ThemeChanged += UpdateThemeButton;
            Closed += (_, _) =>
            {
                ThemeService.ThemeChanged -= UpdateThemeButton;
                CloseDiagram();
            };
        }

        internal void SetModalBackground(bool visible)
        {
            ModalBackground.SetVisible(MainContent, ModalOverlay, visible);
        }

        internal async Task LoadThemeAsync()
        {
            var theme = ThemeCatalog.DefaultName;
            try
            {
                theme = (await _settings.LoadThemeAsync()).Value;
            }
            catch (Exception error) when (SettingsAdapter.IsStorageError(error))
            {
                // Keep the default theme if the settings file is inaccessible.
            }
            ThemeService.ApplyTheme(theme);
        }

        internal Task LoadDatabasesAsync() => Welcome.LoadAsync();

        private void ShowDiagram(string databaseName, object viewer)
        {
            var page = new WorkspacePage(databaseName, viewer);
            page.CloseRequested += CloseDiagram;
            PageHost.Content = page;
        }

        private void CloseDiagram()
        {
            (PageHost.Content as WorkspacePage)?.Dispose();
            PageHost.Content = Welcome;
        }

        private void UpdateThemeButton(string theme)
        {
            ThemeButton.Content = ThemeCatalog.Next(theme).IconName;
        }

        private async void ThemeButton_Click(object sender, RoutedEventArgs e)
        {
            var nextTheme = ThemeCatalog.Next(ThemeService.CurrentTheme).Name;

            ThemeService.ApplyTheme(nextTheme);
            ThemeButton.IsEnabled = false;
            bool saved;
            try
            {
                saved = await _settings.SaveThemeAsync(nextTheme);
            }
            catch (Exception error) when (SettingsAdapter.IsStorageError(error))
            {
                saved = false;
            }
            finally
            {
                ThemeButton.IsEnabled = true;
            }

            if (!saved && IsVisible)
                DialogService.ShowMessage(this, "Theme", "The theme preference could not be saved.",
                    "ic_fluent_error_circle_24_regular", "App.Danger");
        }

        private void MenuButton_Click(object sender, RoutedEventArgs e)
        {
            MenuButton.ContextMenu.PlacementTarget = MenuButton;
            MenuButton.ContextMenu.IsOpen = true;
        }

        private void ModulesMenuItem_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new ModalDialog("Modules", new ModulesPage(_modules), "ic_fluent_puzzle_piece_24_regular")
            {
                Owner = this,
                Width = 760,
                Height = 480
            };
            dialog.ShowDialog();
        }

        private async void SettingsMenuItem_Click(object sender, RoutedEventArgs e)
        {
            var page = new SettingsPage(_settings);
            var dialog = new ModalDialog("Settings", page, "ic_fluent_settings_24_regular")
            {
                Owner = this,
                Width = 720,
                Height = 360
            };
            dialog.ShowDialog();

            // The database location may have changed.
            await LoadDatabasesAsync();
        }

        private void MinimizeButton_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void MaximizeButton_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState == WindowState.Maximized
                ? WindowState.Normal
                : WindowState.Maximized;
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
