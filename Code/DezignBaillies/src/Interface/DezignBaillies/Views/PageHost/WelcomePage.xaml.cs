using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using DezignBaillies.Adapters;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Views.DialogHost;

namespace DezignBaillies.Views.PageHost;

public partial class WelcomePage : UserControl
{
    private IList<DatabaseItemAdapter> _databases = [];

    public ConnectionsAdapter Connections { get; set; } = null!;
    public DatabasesAdapter Databases { get; set; } = null!;
    public AnalysisAdapter Analysis { get; set; } = null!;
    public DiagramAdapter Diagrams { get; set; } = null!;

    /// <summary>Gives the name of the database and the viewer of its diagram.</summary>
    public event Action<string, object>? DiagramOpened;

    public WelcomePage()
    {
        InitializeComponent();
    }

    /// <summary>Prepares the application database, then shows the saved databases or the reason why they are unavailable.</summary>
    public async Task LoadAsync()
    {
        var storageError = await Databases.PrepareStorageAsync();
        if (storageError is null)
            await RefreshAsync();
        else
            Show([], storageError);
    }

    private async Task RefreshAsync()
    {
        try
        {
            Show(await Databases.GetDatabasesAsync(), null);
        }
        catch (Exception error)
        {
            Show([], $"The databases could not be loaded: {error.Message}");
        }
    }

    private void Show(IList<DatabaseItemAdapter> databases, string? storageError)
    {
        _databases = databases;
        StorageError.Text = storageError ?? "";
        ErrorPanel.Visibility = GetVisibility(storageError is not null);
        EmptyPanel.Visibility = GetVisibility(storageError is null && _databases.Count == 0);
        ListPanel.Visibility = GetVisibility(_databases.Count > 0);
        ShowMatchingDatabases();
    }

    public ContextMenu CreateConnectionMenu()
    {
        var menu = new ContextMenu { Style = (Style)FindResource("App.FlatMenu") };
        foreach (var item in Connections.GetDatabaseAnalyses())
        {
            var menuItem = new MenuItem { Header = item.Label, ToolTip = item.ModuleName };
            menuItem.Click += async (_, _) => await AddAndAnalyzeAsync(item);
            menu.Items.Add(menuItem);
        }

        if (menu.Items.Count == 0)
            menu.Items.Add(new MenuItem { Header = "No database modules available", IsEnabled = false });

        return menu;
    }

    private static Visibility GetVisibility(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    #region Search

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        ShowMatchingDatabases();
    }

    private void ShowMatchingDatabases()
    {
        var search = SearchBox.Text.Trim();
        var matches = _databases
            .Where(item => item.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase))
            .ToList();
        DatabaseList.ItemsSource = matches;
        NoMatch.Visibility = GetVisibility(matches.Count == 0);
    }

    #endregion

    #region Diagram

    private async void Database_Click(object sender, RoutedEventArgs e)
    {
        var database = ((DatabaseItemAdapter)((Button)sender).DataContext).Database;
        var window = Window.GetWindow(this);

        // Only one diagram can be opened at a time.
        DatabaseList.IsEnabled = false;
        var (viewer, error) = await Diagrams.OpenAsync(database);
        DatabaseList.IsEnabled = true;

        if (viewer is not null)
            DiagramOpened?.Invoke(database.Name, viewer);
        else
            ShowError("Diagram", $"The diagram for \"{database.Name}\" could not be opened: {error}",
                DialogService.GetFrontWindow(window));
    }

    #endregion

    #region New connection

    private void NewConnection_Click(object sender, RoutedEventArgs e)
    {
        var menu = CreateConnectionMenu();
        menu.PlacementTarget = (Button)sender;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private async Task AddAndAnalyzeAsync(DatabaseAnalysisItemAdapter item)
    {
        var window = Window.GetWindow(this);
        var database = await AddDatabaseAsync(item, window);
        if (database is null)
            return;

        SearchBox.Clear();
        await RefreshAsync();

        var error = await Analysis.AnalyzeAsync(database);
        await RefreshAsync();

        // The user may have opened another dialog during the analysis.
        if (error is not null)
            ShowError("Database analysis", $"Analysis of database \"{database.Name}\" failed: {error}", DialogService.GetFrontWindow(window));
    }

    // Returns null when the user cancels or when the database could not be saved.
    private async Task<IDatabase?> AddDatabaseAsync(DatabaseAnalysisItemAdapter item, Window owner)
    {
        try
        {
            var settings = Connections.CreateConnectionSettings(item.ContributionId);
            var naming = await Databases.GetNamingAsync();
            var name = Connections.Connect(settings, naming, page => ShowConnectionPage(item, page, owner));
            if (name is null)
                return null;

            var (database, refusal) = await Databases.AddAsync(name, settings);
            if (refusal is not null)
                ShowError("New connection", $"The connection '{item.Label}' could not be created: {refusal}", owner);

            return database;
        }
        catch (Exception error)
        {
            // The page comes from a module, so any exception is possible.
            ShowError("New connection", $"The connection '{item.Label}' could not be created: {error.Message}", owner);
            return null;
        }
    }

    private static void ShowError(string title, string message, Window owner)
    {
        DialogService.ShowMessage(owner, title, message, "ic_fluent_error_circle_24_regular", "App.Danger");
    }

    // Cancel, Close and a click outside the dialog all return false.
    private static bool ShowConnectionPage(DatabaseAnalysisItemAdapter item, IConnectionPage page, Window owner)
    {
        var dialog = new ModalDialog($"New connection - {item.Label}", (FrameworkElement)page, "ic_fluent_database_24_regular")
        {
            Owner = owner,
            Width = 560,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize
        };
        return dialog.ShowDialog() == true;
    }

    #endregion
}
