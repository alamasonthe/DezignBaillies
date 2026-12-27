using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using DezignBaillies.Adapters;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Views.DialogHost;
using DezignBaillies.Views.DialogHost.Pages.DatabaseName;

namespace DezignBaillies.Views.PageHost;

public partial class WelcomePage : UserControl
{
    private IList<DatabaseItemAdapter> _databases = [];

    public ConnectionsAdapter Connections { get; set; } = null!;
    public DatabasesAdapter Databases { get; set; } = null!;

    public WelcomePage()
    {
        InitializeComponent();
    }

    /// <summary>Prepares the application database, then shows the saved databases or the reason why they are unavailable.</summary>
    public async Task LoadAsync()
    {
        string? storageError;
        try
        {
            storageError = await Databases.PrepareStorageAsync();
            _databases = storageError is null ? await Databases.GetDatabasesAsync() : [];
        }
        catch (Exception error)
        {
            storageError = $"The databases could not be loaded: {error.Message}";
            _databases = [];
        }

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
            menuItem.Click += async (_, _) => await AddDatabaseAsync(item);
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

    #region New connection

    private void NewConnection_Click(object sender, RoutedEventArgs e)
    {
        var menu = CreateConnectionMenu();
        menu.PlacementTarget = (Button)sender;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private async Task AddDatabaseAsync(DatabaseAnalysisItemAdapter item)
    {
        var owner = Window.GetWindow(this);
        try
        {
            var settings = Connections.CreateConnectionSettings(item.ContributionId);
            var connected = Connections.Connect(settings, page => ShowConnectionPage(item, page, owner));
            if (connected is not null && ShowNamePage(connected, owner))
            {
                SearchBox.Clear();
                await LoadAsync();
            }
        }
        catch (Exception error)
        {
            // The page comes from a module, so any exception is possible.
            DialogService.ShowMessage(owner, "New connection",
                $"The connection '{item.Label}' could not be created: {error.Message}",
                "ic_fluent_error_circle_24_regular", "App.Danger");
        }
    }

    private static bool ShowConnectionPage(DatabaseAnalysisItemAdapter item, IConnectionPage page, Window owner)
    {
        return ShowDialog($"New connection - {item.Label}", (FrameworkElement)page, 560, owner);
    }

    private bool ShowNamePage(IConnectionSettings settings, Window owner)
    {
        var page = new DatabaseNamePage(Connections.ProposeName(settings),
            name => Databases.AddAsync(name, settings));
        return ShowDialog("Database name", page, 440, owner);
    }

    // Cancel, Close and a click outside the dialog all return false.
    private static bool ShowDialog(string title, FrameworkElement page, double width, Window owner)
    {
        var dialog = new ModalDialog(title, page, "ic_fluent_database_24_regular")
        {
            Owner = owner,
            Width = width,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize
        };
        return dialog.ShowDialog() == true;
    }

    #endregion
}
