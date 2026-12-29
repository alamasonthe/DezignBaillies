using System.Windows;
using System.Windows.Data;
using DezignBaillies.Adapters;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures.SqlSyntax;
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

        private string _applicationName;

        private PanelsAdapter _panels = new();

        // The settings are written one after the other.
        private Task _panelsSaving = Task.CompletedTask;

        public MainWindow(SettingsAdapter settings, ConnectionsAdapter connections, DatabasesAdapter databases,
            AnalysisAdapter analysis, DiagramAdapter diagrams, IPerspectiveService perspectives, ISqlSyntaxService syntaxes,
            ModulesAdapter modules)
        {
            _modules = modules;
            _settings = settings;
            InitializeComponent();
            _applicationName = Title;
            Welcome.Connections = connections;
            Welcome.Databases = databases;
            Welcome.Analysis = analysis;
            Welcome.Diagrams = diagrams;
            Welcome.Perspectives = perspectives;
            Welcome.Syntaxes = syntaxes;
            Welcome.Panels = _panels;
            _panels.Chosen += () => _panelsSaving = SavePanelsAsync(_panelsSaving);
            analysis.StatusChanged += status => StatusText.Text = status;
            diagrams.StatusChanged += status => StatusText.Text = status;
            analysis.Completed += ShowAnalysisResult;
            Welcome.DatabaseOpened += ShowWorkspace;
            ThemeService.ThemeChanged += UpdateThemeButton;
            Closing += (_, e) => e.Cancel = PageHost.Content is WorkspacePage page && !page.ConfirmClose();
            Closed += (_, _) =>
            {
                ThemeService.ThemeChanged -= UpdateThemeButton;
                CloseWorkspace();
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

        internal async Task LoadPanelsAsync()
        {
            try
            {
                await _settings.LoadPanelsAsync(_panels);
            }
            catch (Exception error) when (SettingsAdapter.IsStorageError(error))
            {
                // Keep the default panels if the settings file is inaccessible.
            }
        }

        private async Task SavePanelsAsync(Task previous)
        {
            await previous;
            try
            {
                await _settings.SavePanelsAsync(_panels);
            }
            catch (Exception error) when (SettingsAdapter.IsStorageError(error))
            {
                // The choice remains until the application closes. It is not worth a message.
            }
        }

        internal Task LoadDatabasesAsync(Task<string?> preparation) => Welcome.LoadAsync(preparation);

        // The user may be on any page when an analysis ends.
        private async void ShowAnalysisResult(IDatabase database, string? error)
        {
            await Welcome.RefreshAsync();
            if (error is not null)
                DialogService.ShowError(this, "Database analysis", $"Analysis of database \"{database.Name}\" failed: {error}");
        }

        public void ShowWorkspace(WorkspaceAdapter workspace)
        {
            var page = new WorkspacePage(workspace);
            page.CloseRequested += CloseWorkspace;
            PageHost.Content = page;
            SetBinding(TitleProperty, new Binding(nameof(WorkspaceAdapter.Title)) { Source = workspace, StringFormat = $"{{0}} - {_applicationName}" });
        }

        private void CloseWorkspace()
        {
            (PageHost.Content as WorkspacePage)?.Dispose();
            PageHost.Content = Welcome;
            Title = _applicationName;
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
                DialogService.ShowError(this, "Theme", "The theme preference could not be saved.");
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
            await LoadDatabasesAsync(Welcome.Databases.PrepareStorageAsync());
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
