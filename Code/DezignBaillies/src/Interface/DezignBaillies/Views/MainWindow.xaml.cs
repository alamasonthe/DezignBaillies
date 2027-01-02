using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using DezignBaillies.Adapters;
using DezignBaillies.Services;
using DezignBaillies.ViewModels;
using DezignBaillies.ViewModels.Databases;
using DezignBaillies.ViewModels.Workspace;
using DezignBaillies.Contracts.Databases;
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

        private PanelsViewModel _panels;

        private ViewModelFactory _factory;

        private SavedDatabasesViewModel _savedDatabases;

        // The open database, or null.
        private WorkspaceViewModel? _workspace;

        private string _noDatabaseText;

        private IMessageDialog _messages;

        private IFileDialog _files;

        // The settings are written one after the other.
        private Task _panelsSaving = Task.CompletedTask;

        public MainWindow(UserPreferencesService preferences, ModulesAdapter modules, SavedDatabasesViewModel savedDatabases, PanelsViewModel panels,
            ViewModelFactory factory, StatusService status, IMessageDialog messages, IFileDialog files, ConnectionExportService connectionExport)
        {
            _preferences = preferences;
            _modules = modules;
            _savedDatabases = savedDatabases;
            _panels = panels;
            _factory = factory;
            _messages = messages;
            _files = files;
            InitializeComponent();
            CenterInWorkArea();
            StateChanged += (_, _) => ShowWindowState();
            _applicationName = Title;
            _noDatabaseText = DatabaseText.Text;
            _savedDatabases.Opened += ShowWorkspace;
            _savedDatabases.Edited += FollowEditedDatabase;
            _savedDatabases.DisplayChanged += RenewDisplay;
            _savedDatabases.CanChangeDisplay = CanChangeDisplay;
            _savedDatabases.Removed += LeaveRemovedDatabase;
            _savedDatabases.ListChanged += RefreshListsAsync;
            Welcome.SavedDatabases = _savedDatabases;
            Welcome.CompareRequested += ShowComparison;
            Welcome.ExportRequested += async item => await connectionExport.ExportAsync(item.Database);
            DatabasesContent.ExportRequested += async item =>
            {
                CloseDatabases();
                await connectionExport.ExportAsync(item.Database);
            };
            DatabasesContent.ExportAllRequested += async () =>
            {
                CloseDatabases();
                await connectionExport.ExportAllAsync();
            };
            InitializeDatabasesPanel();
            _panels.Chosen += () => _panelsSaving = SavePanelsAsync(_panelsSaving);
            status.Changed += text => StatusText.Text = text;
            _savedDatabases.Analysis.Started += _ => ShowAnalyses();
            _savedDatabases.Analysis.Completed += ShowAnalysisResult;
            ThemeService.ThemeChanged += UpdateThemeButton;
            Closing += (_, e) => e.Cancel = !ConfirmCloseTool() || (PageHost.Content is DatabasePage page && !page.ConfirmClose());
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
                var preferences = _panels.GetPreferences();
                await _preferences.LoadPanelsAsync(preferences);
                _panels.Take(preferences);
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
                await _preferences.SavePanelsAsync(_panels.GetPreferences());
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
            DatabasesContent.ShowAnalyses(_savedDatabases.Analysis);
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
                _messages.ShowError("Structure", $"Reading the structure of database \"{database.Name}\" failed: {error}");
        }

        #region Open database

        public void ShowWorkspace(WorkspaceViewModel workspace)
        {
            CloseTool();

            // Another database may be open.
            (PageHost.Content as DatabasePage)?.Dispose();
            _workspace = workspace;
            var page = new DatabasePage(workspace, _messages, _files);
            page.CloseRequested += CloseWorkspace;
            PageHost.Content = page;
            SetBinding(TitleProperty, new Binding(nameof(WorkspaceViewModel.Name)) { Source = workspace, StringFormat = $"{{0}} - {_applicationName}" });
            DatabaseMark.Tag = "Success";
            DatabaseText.SetBinding(TextBlock.TextProperty, new Binding(nameof(WorkspaceViewModel.Name)) { Source = workspace, Mode = BindingMode.OneWay });
        }

        private void CloseWorkspace()
        {
            (PageHost.Content as DatabasePage)?.Dispose();
            _workspace = null;
            PageHost.Content = Welcome;
            Title = _applicationName;
            DatabaseMark.Tag = null;
            DatabaseText.Text = _noDatabaseText;
        }

        private void FollowEditedDatabase(IDatabase database)
        {
            if (_workspace?.DatabaseId == database.Id)
                _workspace!.TakeConnection(database);
        }

        // An unfinished perspective belongs to the display settings that the database leaves.
        private bool CanChangeDisplay(IDatabase database) =>
            _workspace?.DatabaseId != database.Id || PageHost.Content is not DatabasePage page || page.ConfirmClose();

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

        private void CompareMenuItem_Click(object sender, RoutedEventArgs e) => ShowComparison();

        private async void ShowComparison()
        {
            if (ToolHost.Content is not null)
                return;

            var page = new ComparisonPage(_factory.CreateComparison(), _messages, _files);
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
            // In the middle under the button, like the button in the window.
            DatabasesPopup.CustomPopupPlacementCallback = (popup, button, _) =>
                [new CustomPopupPlacement(new Point((button.Width - popup.Width) / 2, button.Height), PopupPrimaryAxis.Horizontal)];
            // The click that closes the panel must not open it again.
            DatabasesPopup.Opened += (_, _) => DatabasesButton.IsHitTestVisible = false;
            DatabasesPopup.Closed += (_, _) => DatabasesButton.IsHitTestVisible = true;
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
                if (PageHost.Content is not DatabasePage page || page.ConfirmClose())
                    await _savedDatabases.OpenAsync(item);
            };
            DatabasesContent.StructureRequested += async item => await _savedDatabases.Analysis.GetStructureAsync(item.Database);
            DatabasesContent.EditRequested += async item =>
            {
                CloseDatabases();
                await _savedDatabases.EditAsync(item.Database);
            };
            DatabasesContent.RemoveRequested += async item =>
            {
                CloseDatabases();
                await _savedDatabases.RemoveAsync(item.Database);
            };
            DatabasesContent.NewRequested += async type =>
            {
                CloseDatabases();
                await _savedDatabases.AddAndGetStructureAsync(type);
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

        private async void DatabasesButton_Click(object sender, RoutedEventArgs e)
        {
            DatabasesPopup.IsOpen = true;
            var margin = 16;
            DatabasesContent.Clear(ActualWidth - 2 * margin);
            DatabasesContent.Types = _savedDatabases.Connections.GetDatabaseAnalyses();
            await LoadDatabasesPanelAsync();
        }

        private async Task LoadDatabasesPanelAsync()
        {
            var (databases, error) = await _savedDatabases.GetDatabasesAsync();
            DatabasesContent.Show(databases, _workspace?.DatabaseId, error);
        }

        #endregion

        // A long name of a database never covers the sides. In a narrow window, it takes the place of the name of the application.
        private void TitleBar_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            var smallestWidthWithName = 640;
            var largestDatabaseWidth = 420;
            ApplicationText.Visibility = e.NewSize.Width < smallestWidthWithName ? Visibility.Collapsed : Visibility.Visible;
            var available = new Size(double.PositiveInfinity, double.PositiveInfinity);
            ApplicationSide.Measure(available);
            WindowSide.Measure(available);
            var side = Math.Max(ApplicationSide.DesiredSize.Width, WindowSide.DesiredSize.Width);
            DatabasesButton.MaxWidth = Math.Clamp(e.NewSize.Width - 2 * side, 0, largestDatabaseWidth);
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
                _messages.ShowError("Theme", "The theme preference could not be saved.");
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
            var page = new SettingsPage(_preferences, _messages, _files);
            var dialog = new ModalDialog("Settings", page, "ic_fluent_settings_24_regular")
            {
                Owner = this,
                Width = 720,
                Height = 360
            };
            if (dialog.ShowDialog() == true && page.DiagramEngineChanged)
                _workspace?.RefreshDiagramEngine();

            // The database location may have changed.
            await LoadDatabasesAsync(_savedDatabases.Databases.PrepareStorageAsync());
            if (ToolHost.Content is ComparisonPage comparison)
                await comparison.RefreshAsync();
        }

        // The taskbar and a small screen leave less room than the normal size of the window.
        private void CenterInWorkArea()
        {
            var area = SystemParameters.WorkArea;
            (Width, Height) = (Math.Min(Width, area.Width), Math.Min(Height, area.Height));
            (Left, Top) = (area.Left + (area.Width - Width) / 2, area.Top + (area.Height - Height) / 2);
        }

        private void MinimizeButton_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void ShowWindowState()
        {
            var isMaximized = WindowState == WindowState.Maximized;
            MaximizeButton.Content = isMaximized ? "ic_fluent_square_multiple_20_regular" : "ic_fluent_maximize_16_regular";
            System.Windows.Automation.AutomationProperties.SetName(MaximizeButton, isMaximized ? "Restore" : "Maximize");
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
