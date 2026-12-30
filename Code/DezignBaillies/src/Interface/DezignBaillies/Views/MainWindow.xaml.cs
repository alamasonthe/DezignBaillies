using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using DezignBaillies.Adapters;
using DezignBaillies.Services;
using DezignBaillies.ViewModels.Comparison;
using DezignBaillies.ViewModels.Workspace;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures.SqlSyntax;
using DezignBaillies.Contracts.Persistence;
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
        private UserPreferencesService _preferences;

        private ModulesAdapter _modules;

        private string _applicationName;

        private PanelsViewModel _panels = new();

        private DatabaseActions _actions;

        // The open database, or null.
        private WorkspaceViewModel? _workspace;

        private string _noDatabaseText;

        private IDatabaseComparisonService _comparisons;

        private IMigrationService _migrations;

        private IScriptStorage _scripts;

        // The settings are written one after the other.
        private Task _panelsSaving = Task.CompletedTask;

        public MainWindow(UserPreferencesService preferences, ConnectionsService connections, DatabasesService databases,
            AnalysisService analysis, DiagramService diagrams, IPerspectiveService perspectives, IDisplayModelService displayModels, ISqlSyntaxService syntaxes,
            ModulesAdapter modules, IDatabaseComparisonService comparisons, IMigrationService migrations, IScriptStorage scripts)
        {
            _comparisons = comparisons;
            _migrations = migrations;
            _scripts = scripts;
            _modules = modules;
            _preferences = preferences;
            InitializeComponent();
            _applicationName = Title;
            _noDatabaseText = DatabaseText.Text;
            _actions = new DatabaseActions
            {
                Connections = connections,
                Databases = databases,
                Analysis = analysis,
                Diagrams = diagrams,
                Perspectives = perspectives,
                DisplayModels = displayModels,
                Syntaxes = syntaxes,
                Panels = _panels
            };
            _actions.Opened += ShowWorkspace;
            _actions.Edited += FollowEditedDatabase;
            _actions.DisplayChanged += RenewDisplay;
            _actions.CanChangeDisplay = CanChangeDisplay;
            _actions.Removed += LeaveRemovedDatabase;
            _actions.ListChanged += RefreshListsAsync;
            Welcome.Actions = _actions;
            Welcome.AllRequested += ShowDatabases;
            InitializeDatabasesPanel();
            _panels.Chosen += () => _panelsSaving = SavePanelsAsync(_panelsSaving);
            analysis.StatusChanged += status => StatusText.Text = status;
            diagrams.StatusChanged += status => StatusText.Text = status;
            analysis.Started += _ => ShowAnalyses();
            analysis.Completed += ShowAnalysisResult;
            ThemeService.ThemeChanged += UpdateThemeButton;
            Closing += (_, e) => e.Cancel = !ConfirmCloseTool() || (PageHost.Content is WorkspacePage page && !page.ConfirmClose());
            Closed += (_, _) =>
            {
                ThemeService.ThemeChanged -= UpdateThemeButton;
                CloseTool();
                CloseWorkspace();
            };
        }

        private async Task RefreshListsAsync()
        {
            await Welcome.RefreshAsync();
            if (ToolHost.Content is ComparisonPage page)
                await page.RefreshAsync();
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
                theme = (await _preferences.LoadThemeAsync()).Value;
            }
            catch (Exception error) when (UserPreferencesService.IsStorageError(error))
            {
                // Keep the default theme if the settings file is inaccessible.
            }
            ThemeService.ApplyTheme(theme);
        }

        internal async Task LoadPanelsAsync()
        {
            try
            {
                await _preferences.LoadPanelsAsync(_panels);
            }
            catch (Exception error) when (UserPreferencesService.IsStorageError(error))
            {
                // Keep the default panels if the settings file is inaccessible.
            }
        }

        private async Task SavePanelsAsync(Task previous)
        {
            await previous;
            try
            {
                await _preferences.SavePanelsAsync(_panels);
            }
            catch (Exception error) when (UserPreferencesService.IsStorageError(error))
            {
                // The choice remains until the application closes. It is not worth a message.
            }
        }

        internal Task LoadDatabasesAsync(Task<string?> preparation) => Welcome.LoadAsync(preparation);

        private void ShowAnalyses()
        {
            Welcome.ShowAnalyses();
            DatabasesContent.ShowAnalyses(_actions.Analysis);
        }

        // The user may be on any page when an analysis ends.
        private async void ShowAnalysisResult(IDatabase database, string? error)
        {
            await Welcome.RefreshAsync();
            var isShown = DatabasesPopup.IsOpen;
            if (isShown)
                await LoadDatabasesPanelAsync();

            // The panel and the comparison show the error with the database. A dialog would close the panel.
            var isAlreadyTold = isShown || (ToolHost.Content is ComparisonPage page && page.IsAbout(database));
            if (error is not null && !isAlreadyTold)
                DialogService.ShowError(this, "Database analysis", $"Analysis of database \"{database.Name}\" failed: {error}");
        }

        #region Open database

        public void ShowWorkspace(WorkspaceViewModel workspace)
        {
            CloseTool();

            // Another database may be open.
            (PageHost.Content as WorkspacePage)?.Dispose();
            _workspace = workspace;
            var page = new WorkspacePage(workspace);
            page.CloseRequested += CloseWorkspace;
            PageHost.Content = page;
            SetBinding(TitleProperty, new Binding(nameof(WorkspaceViewModel.Title)) { Source = workspace, StringFormat = $"{{0}} - {_applicationName}" });
            DatabaseText.SetBinding(TextBlock.TextProperty, new Binding(nameof(WorkspaceViewModel.Title)) { Source = workspace, Mode = BindingMode.OneWay });
        }

        private void CloseWorkspace()
        {
            (PageHost.Content as WorkspacePage)?.Dispose();
            _workspace = null;
            PageHost.Content = Welcome;
            Title = _applicationName;
            DatabaseText.Text = _noDatabaseText;
        }

        private void FollowEditedDatabase(IDatabase database)
        {
            if (_workspace?.DatabaseId == database.Id)
                _workspace!.TakeConnection(database);
        }

        // An unfinished perspective belongs to the display settings that the database leaves.
        private bool CanChangeDisplay(IDatabase database) =>
            _workspace?.DatabaseId != database.Id || PageHost.Content is not WorkspacePage page || page.ConfirmClose();

        private async void RenewDisplay(IDatabase database)
        {
            if (_workspace?.DatabaseId == database.Id)
                await _workspace!.RenewDisplayAsync();
        }

        private void LeaveRemovedDatabase(IDatabase database)
        {
            if (_workspace?.DatabaseId == database.Id)
                CloseWorkspace();
        }

        #endregion

        #region Tools

        private async void CompareMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (ToolHost.Content is not null)
                return;

            var script = new MigrationScriptViewModel(_scripts);
            var comparison = new ComparisonViewModel(_comparisons, _actions.Databases, _actions.Analysis, _actions.Syntaxes, _migrations, script);
            comparison.StatusChanged += status => StatusText.Text = status;
            script.StatusChanged += status => StatusText.Text = status;
            var page = new ComparisonPage(comparison);
            page.CloseRequested += CloseTool;
            ToolHost.Content = page;
            ToolHost.Visibility = Visibility.Visible;
            PageHost.Visibility = Visibility.Collapsed;
            await page.RefreshAsync(_workspace?.DatabaseId);
        }

        // A script may contain changes of the user.
        private bool ConfirmCloseTool() => ToolHost.Content is not ComparisonPage page || page.ConfirmClose();

        // The diagram, its place and an unfinished perspective are still there.
        private void CloseTool()
        {
            if (ToolHost.Content is not ComparisonPage page)
                return;

            page.Dispose();
            ToolHost.Content = null;
            ToolHost.Visibility = Visibility.Collapsed;
            PageHost.Visibility = Visibility.Visible;
            MenuButton.Focus();
        }

        #endregion

        #region Panel of the databases

        private void InitializeDatabasesPanel()
        {
            DatabasesContent.Opened += async item =>
            {
                CloseDatabases();
                if (!ConfirmCloseTool())
                    return;
                if (_workspace?.DatabaseId == item.Database.Id)
                {
                    // A tool may hide it.
                    CloseTool();
                    return;
                }

                // A perspective may be unfinished.
                if (PageHost.Content is not WorkspacePage page || page.ConfirmClose())
                    await _actions.OpenAsync(item, this);
            };
            DatabasesContent.AnalyzeRequested += async item => await _actions.Analysis.AnalyzeAsync(item.Database);
            DatabasesContent.EditRequested += async item =>
            {
                CloseDatabases();
                await _actions.EditAsync(item.Database, this);
            };
            DatabasesContent.RemoveRequested += async item =>
            {
                CloseDatabases();
                await _actions.RemoveAsync(item.Database, this);
            };
            DatabasesContent.NewRequested += async type =>
            {
                CloseDatabases();
                await _actions.AddAndAnalyzeAsync(type, this);
            };
            DatabasesContent.Left += CloseDatabases;

            // The viewer of a diagram is another window, so a click there only moves the keyboard.
            DatabasesContent.KeyboardLost += () => DatabasesPopup.IsOpen = false;
        }

        private void CloseDatabases()
        {
            DatabasesPopup.IsOpen = false;
            DatabasesButton.Focus();
        }

        private void DatabasesButton_Click(object sender, RoutedEventArgs e) => ShowDatabases();

        private async void ShowDatabases()
        {
            DatabasesPopup.IsOpen = true;
            var margin = 16;
            DatabasesContent.Clear(ActualWidth - DatabasesButton.TranslatePoint(new Point(), this).X - margin);
            DatabasesContent.Types = _actions.Connections.GetDatabaseAnalyses();
            await LoadDatabasesPanelAsync();
        }

        private async Task LoadDatabasesPanelAsync()
        {
            var (databases, error) = await _actions.GetDatabasesAsync();
            DatabasesContent.Show(databases, _workspace?.DatabaseId, error);
        }

        #endregion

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
                saved = await _preferences.SaveThemeAsync(nextTheme);
            }
            catch (Exception error) when (UserPreferencesService.IsStorageError(error))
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
            var page = new SettingsPage(_preferences);
            var dialog = new ModalDialog("Settings", page, "ic_fluent_settings_24_regular")
            {
                Owner = this,
                Width = 720,
                Height = 360
            };
            dialog.ShowDialog();

            // The database location may have changed.
            await LoadDatabasesAsync(_actions.Databases.PrepareStorageAsync());
            if (ToolHost.Content is ComparisonPage comparison)
                await comparison.RefreshAsync();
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
