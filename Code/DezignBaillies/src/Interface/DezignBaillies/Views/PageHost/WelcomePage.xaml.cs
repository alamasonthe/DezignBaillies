using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using DezignBaillies.Adapters;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures.SqlSyntax;
using DezignBaillies.Views.DialogHost;

namespace DezignBaillies.Views.PageHost;

public partial class WelcomePage : UserControl
{
    private IList<DatabaseItemAdapter> _databases = [];

    public ConnectionsAdapter Connections { get; set; } = null!;
    public DatabasesAdapter Databases { get; set; } = null!;
    public AnalysisAdapter Analysis { get; set; } = null!;
    public DiagramAdapter Diagrams { get; set; } = null!;
    public IPerspectiveService Perspectives { get; set; } = null!;
    public ISqlSyntaxService Syntaxes { get; set; } = null!;
    public PanelsAdapter Panels { get; set; } = new();

    /// <summary>Gives the database to show. The receiver disposes it.</summary>
    public event Action<WorkspaceAdapter>? DatabaseOpened;

    public WelcomePage()
    {
        InitializeComponent();
    }

    /// <summary>Shows the saved databases, or the reason why they are unavailable.</summary>
    /// <param name="preparation">Preparation of the application database, already started. It gives the reason of its failure, or null.</param>
    public async Task LoadAsync(Task<string?> preparation)
    {
        var storageError = await preparation;
        if (storageError is null)
            await RefreshAsync();
        else
            Show([], storageError);
    }

    /// <summary>Shows the databases saved at this moment.</summary>
    public async Task RefreshAsync()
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
        LoadingText.Visibility = Visibility.Collapsed;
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

    private void SearchBox_TextChanged()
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

    #region Database

    private async void Database_Click(object sender, RoutedEventArgs e)
    {
        var item = (DatabaseItemAdapter)((Button)sender).DataContext;
        var window = Window.GetWindow(this);
        var workspace = new WorkspaceAdapter(item.Database, item.IsAnalyzed, Analysis, Diagrams, Perspectives)
        {
            Panels = Panels,
            SqlSyntax = Syntaxes.GetSyntax(item.Database)
        };

        // Only one database can be opened at a time.
        DatabaseList.IsEnabled = false;
        var error = await workspace.OpenAsync();
        DatabaseList.IsEnabled = true;

        if (error is null)
        {
            DatabaseOpened?.Invoke(workspace);
            return;
        }

        workspace.Dispose();
        DialogService.ShowError(window!, "Diagram", $"The diagram for \"{item.Name}\" could not be opened: {error}");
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

        SearchBox.Text = "";
        await RefreshAsync();
        await Analysis.AnalyzeAsync(database);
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
                DialogService.ShowError(owner, "New connection", $"The connection '{item.Label}' could not be created: {refusal}");

            return database;
        }
        catch (Exception error)
        {
            // The page comes from a module, so any exception is possible.
            DialogService.ShowError(owner, "New connection", $"The connection '{item.Label}' could not be created: {error.Message}");
            return null;
        }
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
