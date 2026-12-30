using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.Diagrams;
using DezignBaillies.Application.Structure;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.ModuleFeatures;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.Services;
using DezignBaillies.ViewModels;
using DezignBaillies.ViewModels.Databases;
using DezignBaillies.ViewModels.Workspace;
using DezignBaillies.Views.Controls;
using DezignBaillies.Views.DialogHost;
using DezignBaillies.Views.PageHost;
using Microsoft.Extensions.DependencyInjection;
using TestSupport;
using Xunit;
using static Unit.PageElements;

namespace Unit;

internal static class WelcomePageChecks
{
    internal static async Task CheckAsync()
    {
        var databases = new DatabaseServiceStub();
        var structures = new DatabaseStructureServiceStub();
        using var analysis = new AnalysisService(structures, new StatusService());
        var page = new WelcomePage
        {
            SavedDatabases = CreateSavedDatabases(databases, structures, analysis, new DatabaseDiagramServiceStub())
        };
        page.SavedDatabases.ListChanged += page.RefreshAsync;
        var preparation = new TaskCompletionSource<string?>();
        var loading = page.LoadAsync(preparation.Task);
        CheckPanels(page, null);

        preparation.SetResult(null);
        await loading;
        CheckPanels(page, "EmptyPanel");

        databases.Add("Sales", "sqlite");
        databases.Add("Archives", "sqlite");
        await page.LoadAsync(page.SavedDatabases.Databases.PrepareStorageAsync());
        CheckPanels(page, "ListPanel");
        CheckList(page, "Archives", "Sales");
        await CheckDiagramAsync(page, databases);

        // Only the last databases are here. The button leads to the others.
        var all = Find<Button>(page, "AllButton");
        Assert.Equal(Visibility.Collapsed, all.Visibility);
        foreach (var name in new[] { "A", "B", "C", "D" })
            databases.Add(name, "sqlite");
        await page.RefreshAsync();
        CheckList(page, "Archives", "Sales", "D", "C", "B");
        Assert.Equal((Visibility.Visible, "All databases (6)"), (all.Visibility, all.Content));
        var requests = 0;
        page.AllRequested += () => requests++;
        all.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(1, requests);
        CheckDatabasesPanel((await page.SavedDatabases.GetDatabasesAsync()).Databases);
        await CheckAnalysisInPanelAsync(databases);

        databases.StorageError = "The database is locked.";
        await page.LoadAsync(page.SavedDatabases.Databases.PrepareStorageAsync());
        CheckPanels(page, "ErrorPanel");
        Assert.Equal("The database is locked.", Find<TextBlock>(page, "StorageError").Text);
    }

    private static SavedDatabasesViewModel CreateSavedDatabases(DatabaseServiceStub databases, DatabaseStructureServiceStub structures,
        AnalysisService analysis, DatabaseDiagramServiceStub diagrams)
    {
        var displayModels = new DisplayModelRepositoryStub().CreateService();
        var status = new StatusService();
        var services = new ServiceCollection()
            .AddSingleton(analysis)
            .AddSingleton(status)
            .AddSingleton(new DiagramService(structures,
                new DefaultDisplayServiceStub(), diagrams, new TextFileStorageStub(), new FavoriteServiceStub(), status))
            .AddSingleton<IDatabaseExplorationService>(new DatabaseExplorationService())
            .AddSingleton<IDiagramContentService>(new DiagramContentServiceStub())
            .AddSingleton<IObjectDependencyService>(new ObjectDependencyService())
            .AddSingleton<IPerspectiveService>(new PerspectiveServiceStub(new PerspectiveRepositoryStub()))
            .AddSingleton<IDisplayModelService>(displayModels)
            .BuildServiceProvider();
        return new SavedDatabasesViewModel(new DatabaseListViewModel(databases, structures, displayModels, new FeatureCatalog(), TimeProvider.System, analysis), new ConnectionsService(new FeatureCatalog(), null!),
            new DatabasesService(databases, databases), analysis, new MessageDialog(), new ConnectionDialog(),
            new ViewModelFactory(services, new PanelsViewModel(), new SyntaxServiceStub()));
    }

    private static async Task CheckDiagramAsync(WelcomePage page, DatabaseServiceStub databases)
    {
        var structures = new DatabaseStructureServiceStub { TableCounts = new Dictionary<int, int> { [1] = 3 } };
        var diagrams = new DatabaseDiagramServiceStub();
        using var analysis = new AnalysisService(structures, new StatusService());
        page.SavedDatabases = CreateSavedDatabases(databases, structures, analysis, diagrams);
        using var renewals = new SemaphoreSlim(0);
        page.SavedDatabases.ListChanged += async () =>
        {
            await page.RefreshAsync();
            renewals.Release();
        };
        WorkspaceViewModel? opened = null;
        page.SavedDatabases.Opened += workspace => opened = workspace;
        await page.LoadAsync(page.SavedDatabases.Databases.PrepareStorageAsync());
        page.Measure(new Size(800, 600));
        page.Arrange(new Rect(0, 0, 800, 600));
        page.UpdateLayout();

        var list = Find<ItemsControl>(Find<DatabaseList>(page, "RecentList"), "Rows");
        // Each opening renews the list.
        IList<Button> GetRows()
        {
            page.UpdateLayout();
            return list.Items.Cast<object>()
                .Select(item => (ContentPresenter)list.ItemContainerGenerator.ContainerFromItem(item))
                .Select(container => Assert.IsType<Border>(VisualTreeHelper.GetChild(container, 0)))
                .Select(border => Assert.IsType<Button>(((Grid)border.Child).Children[0]))
                .ToList();
        }

        // An opening is saved in the background, renews the list, then ends in the work that waits in this thread.
        async Task WaitForEndOfOpeningAsync()
        {
            await renewals.WaitAsync();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        }

        // The analyzed database is now the first one.
        CheckList(page, "Sales", "Archives");
        Assert.Equal("sqlite  ·  3 tables", AutomationProperties.GetHelpText(GetRows()[0]));

        GetRows()[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Single(diagrams.Requested);
        Assert.Equal(("Sales", diagrams.Viewer), (opened!.Name, opened.Viewer));
        Assert.IsType<SqlSyntaxStub>(opened.SqlSyntax);

        // Only one database opens at a time.
        GetRows()[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal("Sales", opened.Name);
        await WaitForEndOfOpeningAsync();
        Assert.NotNull(databases.Databases[0].LastOpenedAt);
        GetRows()[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(("Archives", null), (opened.Name, opened.Viewer));
        Assert.Single(diagrams.Requested);
        await WaitForEndOfOpeningAsync();
        Assert.NotNull(databases.Databases[1].LastOpenedAt);
        structures.TableCounts = new Dictionary<int, int>();
    }

    private static void CheckPanels(WelcomePage page, string? visiblePanel)
    {
        foreach (var name in new[] { "ListPanel", "EmptyPanel", "ErrorPanel" })
            Assert.Equal(name == visiblePanel ? Visibility.Visible : Visibility.Collapsed, Find<StackPanel>(page, name).Visibility);
        Assert.Equal(visiblePanel is null ? Visibility.Visible : Visibility.Collapsed, Find<TextBlock>(page, "LoadingText").Visibility);
    }

    private static void CheckList(WelcomePage page, params string[] names)
    {
        Assert.Equal(names, Find<DatabaseList>(page, "RecentList").Items.Select(item => item.Name));
    }

    private static void CheckDatabasesPanel(IList<DatabaseItemViewModel> items)
    {
        var panel = new DatabasesPanel();
        var list = Find<DatabaseList>(panel, "List");
        var search = Find<SearchField>(panel, "SearchBox");
        var message = Find<TextBlock>(panel, "Message");
        IEnumerable<string> GetNames() => list.Items.Select(item => item.Name);

        panel.Clear(500);
        Assert.Equal("Loading databases...", message.Text);
        panel.Show(items, 1, null);
        Assert.Equal(["A", "Archives", "B", "C", "D", "Sales"], GetNames());
        Assert.Equal("Sales", Assert.Single(list.Items, item => item.IsOpen).Name);
        Assert.Equal("", message.Text);

        search.Text = " ar ";
        Assert.Equal(["Archives"], GetNames());
        search.Text = "unknown";
        Assert.Equal((0, "No databases match your search."), (list.Items.Count, message.Text));
        panel.Clear(500);
        Assert.Equal("", search.Text);
        panel.Show([], null, null);
        Assert.Equal("No databases yet.", message.Text);
        panel.Show([], null, "Locked.");
        Assert.Equal("Locked.", message.Text);

        panel.Types = [];
        Assert.Equal(Visibility.Visible, Find<TextBlock>(panel, "NoTypeText").Visibility);
        panel.Types = [new() { ContributionId = "one", Label = "One", ModuleName = "First module" }];
        Assert.Equal(Visibility.Collapsed, Find<TextBlock>(panel, "NoTypeText").Visibility);
    }

    // The lines stay the same, because a new line would lose the keyboard and close the panel.
    private static async Task CheckAnalysisInPanelAsync(DatabaseServiceStub databases)
    {
        var structure = new TaskCompletionSource<IDatabaseStructure>();
        var structures = new DatabaseStructureServiceStub { Analysis = () => structure.Task };
        using var analysis = new AnalysisService(structures, new StatusService());
        var savedDatabases = CreateSavedDatabases(databases, structures, analysis, new DatabaseDiagramServiceStub());
        var panel = new DatabasesPanel();
        var list = Find<DatabaseList>(panel, "List");
        panel.AnalyzeRequested += async item => await savedDatabases.Analysis.AnalyzeAsync(item.Database);
        savedDatabases.Analysis.Started += _ => panel.ShowAnalyses(savedDatabases.Analysis);
        panel.Clear(500);
        panel.Show((await savedDatabases.GetDatabasesAsync()).Databases, null, null);
        panel.Measure(new Size(double.PositiveInfinity, 400));
        panel.Arrange(new Rect(panel.DesiredSize));
        panel.UpdateLayout();
        Assert.InRange(panel.ActualWidth, 320, 500);

        var rows = Find<ItemsControl>(list, "Rows").ItemContainerGenerator;
        var container = (ContentPresenter)rows.ContainerFromIndex(0);
        var row = (Grid)((Border)VisualTreeHelper.GetChild(container, 0)).Child;
        var item = list.Items[0];
        var button = row.Children.OfType<Button>().Single(child => AutomationProperties.GetName(child) == $"Analyze {item.Name}");
        var details = item.Details;
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal((true, "Analyzing...", ""), (item.IsAnalyzing, item.DetailsText, item.ErrorText));
        Assert.Equal((true, "The analysis is running"), (button.IsEnabled, button.ToolTip));
        Assert.Single(list.Items, other => other.IsAnalyzing);

        // A panel opened again also shows it.
        Assert.Single((await savedDatabases.GetDatabasesAsync()).Databases, other => other.IsAnalyzing);

        structure.SetException(new InvalidOperationException("No password."));
        while (savedDatabases.Analysis.IsRunning(item.Database))
            await Dispatcher.Yield(DispatcherPriority.Background);
        panel.Show((await savedDatabases.GetDatabasesAsync()).Databases, null, null);
        Assert.Same(item, list.Items[0]);
        Assert.Same(container, rows.ContainerFromIndex(0));
        Assert.Equal((false, details, "The last analysis failed: No password."), (item.IsAnalyzing, item.DetailsText, item.ErrorText));
    }

    private class SyntaxServiceStub : ISqlSyntaxService
    {
        public ISqlSyntax? GetSyntax(IDatabase database) => new SqlSyntaxStub();
    }
}
