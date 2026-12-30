using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using DezignBaillies.ViewModels.Databases;

namespace DezignBaillies.Views.PageHost;

public partial class WelcomePage : UserControl
{
    public DatabaseActions Actions { get; set; } = null!;

    /// <summary>Number of databases shown. The others are in the panel of the title bar.</summary>
    public int RecentCount { get; set; } = 5;

    /// <summary>The user wants to see all the databases.</summary>
    public event Action? AllRequested;

    public WelcomePage()
    {
        InitializeComponent();
        RecentList.Opened += async item => await Actions.OpenAsync(item, Window.GetWindow(this)!);
        RecentList.AnalyzeRequested += async item => await Actions.Analysis.AnalyzeAsync(item.Database);
        RecentList.EditRequested += async item => await Actions.EditAsync(item.Database, Window.GetWindow(this)!);
        RecentList.RemoveRequested += async item => await Actions.RemoveAsync(item.Database, Window.GetWindow(this)!);
    }

    /// <summary>Shows the last databases, or the reason why they are unavailable.</summary>
    /// <param name="preparation">Preparation of the application database, already started. It gives the reason of its failure, or null.</param>
    public async Task LoadAsync(Task<string?> preparation)
    {
        var storageError = await preparation;
        if (storageError is null)
            await RefreshAsync();
        else
            Show([], storageError);
    }

    /// <summary>Shows the last databases saved at this moment.</summary>
    public async Task RefreshAsync()
    {
        var (databases, error) = await Actions.GetDatabasesAsync();
        Show(databases, error);
    }

    /// <summary>Shows which databases are being analyzed.</summary>
    public void ShowAnalyses() => RecentList.ShowAnalyses(Actions.Analysis);

    private void Show(IList<DatabaseItemViewModel> databases, string? storageError)
    {
        RecentList.Items = DatabaseItemViewModel.Merge(RecentList.Items, databases.Take(RecentCount).ToList());
        AllButton.Content = $"All databases ({databases.Count})";
        StorageError.Text = storageError ?? "";
        LoadingText.Visibility = Visibility.Collapsed;
        ErrorPanel.Visibility = GetVisibility(storageError is not null);
        EmptyPanel.Visibility = GetVisibility(storageError is null && databases.Count == 0);
        ListPanel.Visibility = GetVisibility(databases.Count > 0);
        AllButton.Visibility = GetVisibility(databases.Count > RecentCount);
    }

    private static Visibility GetVisibility(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    private void All_Click(object sender, RoutedEventArgs e) => AllRequested?.Invoke();

    private void NewConnection_Click(object sender, RoutedEventArgs e)
    {
        var menu = Actions.CreateConnectionMenu(() => Window.GetWindow(this)!);
        menu.PlacementTarget = (Button)sender;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }
}
