using DezignBaillies.Services;
using DezignBaillies.ViewModels.Workspace;
using DezignBaillies.Application;
using DezignBaillies.Application.Diagrams;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Structure;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public sealed class WorkspaceViewModelTests : IDisposable
{
    private EntityFactory Factory { get; set; } = new();
    private StatusService Status { get; set; } = new();
    private AnalysisServiceTests.StructuresStub Structures { get; set; }
    private DiagramServiceTests.DiagramsStub Diagrams { get; set; } = new() { Viewer = new ViewerStub() };
    private DiagramServiceTests.ExplorationStub Exploration { get; set; } = new();
    private TaskCompletionSource<IDatabaseStructure> Structure { get; set; } = new();
    private AnalysisService Analysis { get; set; }
    private PerspectivesViewModelTests.RepositoryStub Perspectives { get; set; } = new();
    private DiagramServiceTests.FavoritesStub Favorites { get; set; } = new();
    private IList<string> Errors { get; set; } = [];

    public WorkspaceViewModelTests()
    {
        Structures = new AnalysisServiceTests.StructuresStub { Analysis = () => Structure.Task };
        Analysis = new AnalysisService(Structures, Status);
    }

    public void Dispose() => Analysis.Dispose();

    [Fact]
    public async Task NewDiagramReplacesThePreviousOneOnlyWhenItIsReady()
    {
        using var workspace = await OpenAsync(1, true);
        var first = (ViewerStub)Diagrams.Viewer;
        Assert.Same(first, workspace.Viewer);

        var second = new ViewerStub();
        Diagrams.Viewer = second;
        var analysis = workspace.AnalyzeAsync();
        Assert.False(workspace.CanAnalyze);
        Assert.Same(first, workspace.Viewer);

        Structure.SetResult(Factory.CreateDatabaseStructure([]));
        await analysis;

        Assert.True(workspace.CanAnalyze);
        Assert.Same(second, workspace.Viewer);
        Assert.Equal(1, first.DisposeCount);
        Assert.Equal(0, second.DisposeCount);
        Assert.Empty(Errors);
    }

    [Fact]
    public async Task FailureKeepsThePreviousDiagram()
    {
        using var workspace = await OpenAsync(1, true);
        var viewer = workspace.Viewer;
        Structure.SetException(new InvalidOperationException("Unreadable."));

        await workspace.AnalyzeAsync();

        Assert.True(workspace.CanAnalyze);
        Assert.Same(viewer, workspace.Viewer);
        Assert.Single(Diagrams.Requested);
        Assert.Empty(Errors);
    }

    [Fact]
    public async Task FailureOfTheDiagramAfterAnAnalysisIsExplained()
    {
        using var workspace = await OpenAsync(1, true);
        var viewer = workspace.Viewer;
        Diagrams.Error = "No viewer.";
        Structure.SetResult(Factory.CreateDatabaseStructure([]));

        await workspace.AnalyzeAsync();

        Assert.Same(viewer, workspace.Viewer);
        Assert.Equal(["Database \"Sales\" was analyzed, but its new diagram could not be shown: No viewer."], Errors);
    }

    [Fact]
    public async Task DatabaseWithoutStructureIsOpenedThenAnalyzed()
    {
        using var workspace = await OpenAsync(1, false);
        Assert.Empty(Diagrams.Requested);
        Assert.Null(workspace.Viewer);
        Assert.Contains("Select Analyze", workspace.Message);

        var analysis = workspace.AnalyzeAsync();
        Assert.Contains("being analyzed", workspace.Message);
        Structure.SetResult(Factory.CreateDatabaseStructure([]));
        await analysis;

        Assert.Same(Diagrams.Viewer, workspace.Viewer);
        Assert.Equal("", workspace.Message);
    }

    [Fact]
    public async Task RunningAnalysisIsNotStartedAgainAndItsResultIsShown()
    {
        // As after a new connection, when the user opens the database before the end of its analysis.
        var running = Analysis.AnalyzeAsync(CreateDatabase(1));
        using var workspace = await OpenAsync(1, false);
        using var other = await OpenAsync(2, false);
        Assert.False(workspace.CanAnalyze);
        Assert.True(other.CanAnalyze);

        await workspace.AnalyzeAsync();
        Assert.Equal(1, Structures.CallCount);
        Structure.SetResult(Factory.CreateDatabaseStructure([]));
        await running;

        Assert.True(workspace.CanAnalyze);
        Assert.NotNull(workspace.Viewer);
        Assert.Null(other.Viewer);
    }

    [Fact]
    public async Task ClosedPageIgnoresALateResult()
    {
        var workspace = await OpenAsync(1, true);
        var first = (ViewerStub)Diagrams.Viewer;
        var diagram = new TaskCompletionSource<IDatabaseDiagram>();
        Diagrams.Opening = () => diagram.Task;
        Structure.SetResult(Factory.CreateDatabaseStructure([]));
        await workspace.AnalyzeAsync();

        workspace.Dispose();
        var late = new ViewerStub();
        diagram.SetResult(new DatabaseDiagram { Viewer = late });

        Assert.Null(workspace.Viewer);
        Assert.Equal(1, first.DisposeCount);
        Assert.Equal(1, late.DisposeCount);

        await Analysis.AnalyzeAsync(CreateDatabase(1));
        Assert.Equal(2, Diagrams.Requested.Count);
    }

    [Fact]
    public async Task TablesAreSortedAndSearched()
    {
        Exploration.Structure = CreateStructure("orders", "Customers", "Countries");
        using var workspace = await OpenAsync(1, true);
        Assert.Equal("Countries Customers orders", GetNames(workspace));

        workspace.Tables.Search = " ORD ";
        Assert.Equal("orders", GetNames(workspace));
        Assert.False(workspace.Tables.HasNoMatch);
        workspace.Tables.Search = "unknown";
        Assert.True(workspace.Tables.HasNoMatch);
    }

    [Fact]
    public async Task SchemaIsShownWhenThereAreSeveral()
    {
        Exploration.Structure = Factory.CreateDatabaseStructure([
            .. CreateStructure("Orders").Schemas, Factory.CreateSchema(null, "empty", [], [], [], [])]);
        using var single = await OpenAsync(1, true);
        Assert.Equal("Orders", GetNames(single));

        Exploration.Structure.Schemas[1].Tables.Add(Factory.CreateTable("empty", "Orders", [], null, []));
        using var several = await OpenAsync(1, true);
        Assert.Equal("dbo.Orders empty.Orders", GetNames(several));
    }

    [Fact]
    public async Task SelectedTableReplacesTheDiagramThenTheEntireDatabaseReturns()
    {
        Exploration.Structure = CreateStructure("Orders", "Customers");
        using var workspace = await OpenAsync(1, true);
        Assert.True(workspace.IsEntireDatabase);
        Assert.Equal("Sales", workspace.DiagramName);

        var orders = workspace.Tables.MatchingTables[1];
        workspace.Show(orders);
        Assert.True(orders.IsSelected);
        Assert.False(workspace.IsEntireDatabase);
        Assert.Equal("Sales - Orders", workspace.DiagramName);

        workspace.Show(null);
        Assert.False(orders.IsSelected);
        Assert.Equal("Sales", workspace.DiagramName);
        Assert.Equal([Exploration.Structure, Exploration.Neighborhood, Exploration.Structure], Diagrams.Requested);
    }

    [Fact]
    public async Task FailureReturnsToTheShownTable()
    {
        Exploration.Structure = CreateStructure("Orders", "Customers");
        using var workspace = await OpenAsync(1, true);
        workspace.Show(workspace.Tables.MatchingTables[0]);
        Diagrams.Error = "Too large.";
        workspace.Show(workspace.Tables.MatchingTables[1]);

        Assert.Equal(["The diagram for \"Orders\" could not be shown: Too large."], Errors);
        Assert.Equal((true, false), (workspace.Tables.MatchingTables[0].IsSelected, workspace.Tables.MatchingTables[1].IsSelected));
        Assert.Equal("Sales - Customers", workspace.DiagramName);
    }

    [Fact]
    public async Task OptionsStartWithTheSettingsAndRenewTheDiagramWithoutAnalysis()
    {
        Diagrams.DefaultOptions = new DiagramOptions { Layout = DiagramLayoutEnum.Vertical };
        Exploration.Structure = CreateStructure("Orders", "Customers");
        using var workspace = await OpenAsync(1, true);
        Assert.Equal((DiagramLayoutEnum.Vertical, true), (workspace.Layout, workspace.ShowTypes));

        workspace.Layout = DiagramLayoutEnum.Horizontal;
        workspace.Show(workspace.Tables.MatchingTables[1]);
        workspace.ShowTypes = false;
        workspace.ShowTypes = false;
        Assert.Equal([(DiagramLayoutEnum.Vertical, true), (DiagramLayoutEnum.Horizontal, true), (DiagramLayoutEnum.Horizontal, true), (DiagramLayoutEnum.Horizontal, false)],
            Diagrams.RequestedOptions.Select(options => (options.Layout, options.ShowTypes)));
        Assert.Equal(["Orders", "Orders"], Exploration.Explored);

        Diagrams.Error = "Too large.";
        workspace.ShowTypes = true;
        Assert.False(workspace.ShowTypes);
        Assert.Equal(["The diagram for \"Orders\" could not be shown: Too large."], Errors);

        Diagrams.Error = null;
        Structure.SetResult(Exploration.Structure);
        await workspace.AnalyzeAsync();
        Assert.Equal((DiagramLayoutEnum.Horizontal, false), (Diagrams.RequestedOptions[^1].Layout, Diagrams.RequestedOptions[^1].ShowTypes));
    }

    [Fact]
    public async Task ShownFieldsStartWithTheSettingsAndStayAfterAnAnalysis()
    {
        Exploration.DefaultColumns = ColumnDisplayEnum.None;
        Exploration.Structure = CreateStructure("Orders", "Customers");
        using var workspace = await OpenAsync(1, true);
        var (all, none) = (workspace.AvailableColumnDisplays[0], workspace.AvailableColumnDisplays[^1]);
        Assert.Equal((none, true, false), (workspace.ColumnDisplay, none.IsSelected, all.IsSelected));

        workspace.ColumnDisplay = none;
        Assert.Equal([ColumnDisplayEnum.None], Exploration.RequestedColumns);

        Diagrams.Error = "Too large.";
        workspace.ColumnDisplay = all;
        Assert.Equal((none, true, false), (workspace.ColumnDisplay, none.IsSelected, all.IsSelected));
        Assert.Single(Errors);

        Diagrams.Error = null;
        workspace.ColumnDisplay = all;
        workspace.ColumnDisplay = none;
        Structure.SetResult(Exploration.Structure);
        await workspace.AnalyzeAsync();
        Assert.Equal((none, ColumnDisplayEnum.None), (workspace.ColumnDisplay, Exploration.RequestedColumns[^1]));
    }

    [Fact]
    public async Task StarChangesTheFavoriteWithoutANewDiagram()
    {
        using var workspace = await OpenFavoritesAsync();
        var viewer = (ExplorableViewerStub)workspace.Viewer!;
        Assert.True(workspace.CanShowFavorites && workspace.ShowFavorites);
        Assert.Equal([("table1.2", false), ("table1.3", false)], GetStars(viewer));

        viewer.ClickStar("table1.2");
        viewer.ClickStar("unknown");
        Assert.Equal([("table1.2", true), ("table1.3", false)], GetStars(viewer));
        Assert.Equal(("dbo", "Orders", "Date"), Assert.Single(Favorites.Saved));

        // A failure restores the star.
        Favorites.Error = "The disk is full.";
        viewer.ClickStar("table1.2");
        Assert.Equal([("table1.2", true), ("table1.3", false)], GetStars(viewer));
        Assert.Equal(["The favorites could not be saved: The disk is full."], Errors);
        Favorites.Error = null;
        viewer.ClickStar("table1.2");
        Assert.Empty(Favorites.Saved);
        Assert.Single(Diagrams.Requested);
        Assert.Empty(viewer.Shown);
    }

    [Fact]
    public async Task RemovedFavoriteIsHiddenAndItsTableStaysInPlace()
    {
        Favorites.Saved.Add(("dbo", "Orders", "Date"));
        Exploration.DefaultColumns = ColumnDisplayEnum.KeysAndFavorites;
        using var workspace = await OpenFavoritesAsync();
        var viewer = (ExplorableViewerStub)workspace.Viewer!;
        Assert.Equal([("table1.2", true)], GetStars(viewer));

        // A second click during the saving is ignored.
        var saving = new TaskCompletionSource();
        Favorites.Saving = saving.Task;
        viewer.ClickStar("table1.2");
        viewer.ClickStar("table1.2");
        Assert.Equal([("table1.2", false)], GetStars(viewer));
        Assert.Empty(viewer.Shown);

        saving.SetResult();
        Assert.Equal("table1", Assert.Single(viewer.Shown).TableId);
        Assert.Empty(GetStars(viewer));
        Assert.Empty(Favorites.Saved);
        Assert.Same(viewer, workspace.Viewer);
    }

    [Fact]
    public async Task FavoritesStayAfterAnAnalysisAndTheirStarsCanBeHidden()
    {
        using var workspace = await OpenFavoritesAsync();
        ((ExplorableViewerStub)workspace.Viewer!).ClickStar("table1.3");
        Structure.SetResult(Exploration.Structure = CreateFavorites("Added", "Date", "Comment"));
        await workspace.AnalyzeAsync();
        Assert.Equal([("table1.2", false), ("table1.3", false), ("table1.4", true)], GetStars((ExplorableViewerStub)workspace.Viewer!));

        workspace.ShowFavorites = false;
        Assert.Empty(((ExplorableViewerStub)workspace.Viewer!).ColumnMarks);
        Assert.DoesNotContain(ColumnMarkEnum.Favorite, Diagrams.RequestedOptions[^1].Marks);

        // The choice of the option stays while the stars have no place.
        workspace.ShowFavorites = true;
        workspace.ColumnDisplay = workspace.AvailableColumnDisplays[^1];
        Assert.Equal((false, true), (workspace.CanShowFavorites, workspace.ShowFavorites));
        workspace.ColumnDisplay = workspace.AvailableColumnDisplays[0];
        Diagrams.Viewer = new ViewerStub();
        workspace.ShowTypes = false;
        Assert.False(workspace.CanShowFavorites);
    }

    [Fact]
    public async Task UnreadableFavoritesAreExplainedAndHaveNoStar()
    {
        Favorites.Error = "The table is missing.";
        using var workspace = await OpenFavoritesAsync();
        Assert.Equal(["The favorites could not be read: The table is missing."], Errors);
        Assert.False(workspace.CanShowFavorites);
        Assert.Empty(((ExplorableViewerStub)workspace.Viewer!).ColumnMarks);

        Favorites.Error = null;
        Structure.SetResult(CreateFavorites("Date", "Comment"));
        await workspace.AnalyzeAsync();
        Assert.True(workspace.CanShowFavorites);
    }

    private async Task<WorkspaceViewModel> OpenFavoritesAsync()
    {
        Exploration.Structure = CreateFavorites("Date", "Comment");
        Diagrams.Viewer = new ExplorableViewerStub();
        return await OpenAsync(1, true);
    }

    private IDatabaseStructure CreateFavorites(params string[] columns)
    {
        var id = Factory.CreateColumn("Id", "int", false);
        var table = Factory.CreateTable("dbo", "Orders", [id, .. columns.Select(name => Factory.CreateColumn(name, "int", true))],
            Factory.CreatePrimaryKey(null, [id]), []);
        return Factory.CreateDatabaseStructure([Factory.CreateSchema(1, "dbo", [table], [], [], [])]);
    }

    private static IEnumerable<(string, bool)> GetStars(ExplorableViewerStub viewer) =>
        GetMarks(viewer, ColumnMarkEnum.Favorite);

    private static IEnumerable<(string, bool)> GetMarks(ExplorableViewerStub viewer, ColumnMarkEnum mark) =>
        viewer.ColumnMarks.TryGetValue(mark, out var columns) ? columns.Select(item => (item.Key, item.Value)) : [];

    private static string GetBookmarks(ExplorableViewerStub viewer) =>
        string.Join(' ', GetMarks(viewer, ColumnMarkEnum.PerspectiveFavorite).Select(item => item.Item1[5..] + (item.Item2 ? "*" : "")));

    // Lines references Orders. The perspective contains only Orders.
    private async Task<ExplorableViewerStub> OpenBillingAsync()
    {
        var order = Factory.CreateColumn("OrderId", "int", false);
        var structure = CreateFavorites("Date", "Comment");
        var orders = structure.Schemas[0].Tables[0];
        structure.Schemas[0].Tables.Add(Factory.CreateTable("dbo", "Lines", [order, Factory.CreateColumn("Price", "int", true)], null,
            [Factory.CreateForeignKey("key", orders, [(order, orders.Columns[0])])]));
        Exploration.Structure = structure;
        Perspectives.Saved.Add(Factory.CreatePerspective(1, "Billing", [("dbo", "Orders")]));
        var viewer = new ExplorableViewerStub();
        Diagrams.Viewer = viewer;
        viewer.Workspace = await OpenAsync(1, true);
        return viewer;
    }

    [Fact]
    public async Task BookmarkIsSavedAtOnceForTheTablesOfThePerspectiveOnly()
    {
        var viewer = await OpenBillingAsync();
        using var workspace = viewer.Workspace;
        Assert.Equal((true, false, true, ""), (workspace.CanShowFavorites, workspace.CanShowPerspectiveFavorites, workspace.ShowPerspectiveFavorites, GetBookmarks(viewer)));
        viewer.ClickBookmark("table1.2");

        workspace.Perspectives.Open(workspace.Perspectives.Items[0]);
        Assert.Equal((true, "1.2 1.3"), (workspace.CanShowPerspectiveFavorites, GetBookmarks(viewer)));

        // A neighbor has a star, but no bookmark.
        viewer.Click("table1");
        Assert.Equal(["Lines", "Orders"], GetVisible(workspace));
        Assert.Equal(("1.2 1.3", 3), (GetBookmarks(viewer), GetStars(viewer).Count()));
        var count = Diagrams.Requested.Count;
        viewer.ClickBookmark("table1.3");
        viewer.ClickBookmark("table2.2");
        viewer.ClickStar("table1.2");
        Assert.Equal(("1.2 1.3*", count), (GetBookmarks(viewer), Diagrams.Requested.Count));
        Assert.Equal([("Billing", "Comment", true)], Perspectives.FavoriteChanges);
        Assert.Equal(("dbo", "Orders", "Date"), Assert.Single(Favorites.Saved));

        Perspectives.Error = "The disk is full.";
        viewer.ClickBookmark("table1.3");
        Assert.Equal("1.2 1.3*", GetBookmarks(viewer));
        Assert.Equal(["The favorites of the perspective \"Billing\" could not be saved: The disk is full."], Errors);

        // Both options are independent, and their choice stays in the other diagrams.
        workspace.ShowFavorites = false;
        Assert.Equal(("1.2 1.3*", 0), (GetBookmarks(viewer), GetStars(viewer).Count()));
        workspace.ShowFavorites = true;
        workspace.ShowPerspectiveFavorites = false;
        Assert.Equal(("", 3), (GetBookmarks(viewer), GetStars(viewer).Count()));
        workspace.Show(null);
        Assert.Equal((false, false), (workspace.CanShowPerspectiveFavorites, workspace.ShowPerspectiveFavorites));
    }

    [Fact]
    public async Task BookmarksFollowTheEditedTables()
    {
        var viewer = await OpenBillingAsync();
        using var workspace = viewer.Workspace;
        var perspectives = workspace.Perspectives;

        // The entire database is shown during the creation.
        perspectives.Start();
        Assert.Equal((true, ""), (workspace.CanShowPerspectiveFavorites, GetBookmarks(viewer)));
        perspectives.Add(workspace.Tables.MatchingTables[0]);
        Assert.Equal("2.2", GetBookmarks(viewer));
        perspectives.Add(workspace.Tables.MatchingTables[1]);
        Assert.Equal("1.2 1.3 2.2", GetBookmarks(viewer));
        var count = Diagrams.Requested.Count;
        viewer.ClickBookmark("table2.2");
        viewer.ClickBookmark("table1.2");
        Assert.Equal("1.2* 1.3 2.2*", GetBookmarks(viewer));

        // The favorite of a removed table waits for its return.
        perspectives.Remove(perspectives.Tables[0]);
        Assert.Equal("1.2* 1.3", GetBookmarks(viewer));
        viewer.ClickBookmark("table2.2");
        perspectives.Add(workspace.Tables.MatchingTables[0]);
        Assert.Equal(("1.2* 1.3 2.2*", count), (GetBookmarks(viewer), Diagrams.Requested.Count));
        Assert.Empty(Perspectives.FavoriteChanges);
        perspectives.Name = "Stock";
        await perspectives.SaveAsync();
        Assert.Equal([("dbo", "Lines", "Price"), ("dbo", "Orders", "Date")], Perspectives.Saved[1].FavoriteColumns.Order());
        Assert.Equal("1.2* 1.3 2.2*", GetBookmarks(viewer));

        // A canceled edition forgets its favorites.
        perspectives.Open(perspectives.Items[0]);
        perspectives.Edit(perspectives.Items[0]);
        viewer.ClickBookmark("table1.3");
        Assert.Equal((true, "1.2 1.3*"), (perspectives.HasChanges, GetBookmarks(viewer)));
        perspectives.Cancel();
        Assert.Equal("1.2 1.3", GetBookmarks(viewer));

        // A new perspective has its own bookmarks, even above the diagram of another one.
        viewer.ClickBookmark("table1.2");
        perspectives.Start();
        Assert.Equal("", GetBookmarks(viewer));
        perspectives.Cancel();
        Assert.Equal("1.2* 1.3", GetBookmarks(viewer));
        Assert.Empty(Errors);
    }

    [Fact]
    public async Task FavoritesOfThePerspectiveAreShownWithItOnly()
    {
        var viewer = await OpenBillingAsync();
        using var workspace = viewer.Workspace;
        var (favorites, all) = (workspace.AvailableColumnDisplays[2], workspace.AvailableColumnDisplays[3]);
        workspace.ColumnDisplay = all;
        Assert.Equal((false, ColumnDisplayEnum.All), (all.IsAvailable, workspace.ColumnDisplay.Display));

        var billing = workspace.Perspectives.Items[0];
        workspace.Perspectives.Open(billing);
        viewer.ClickBookmark("table1.3");
        workspace.ColumnDisplay = all;
        Assert.Equal((true, true, "1.3*"), (all.IsAvailable, all.IsSelected, GetBookmarks(viewer)));

        // Without perspective, only its favorites disappear. The choice comes back with it.
        workspace.Show(null);
        Assert.Equal((favorites, true, false, false), (workspace.ColumnDisplay, favorites.IsSelected, all.IsSelected, all.IsAvailable));
        Assert.Equal(ColumnDisplayEnum.KeysAndFavorites, Exploration.RequestedColumns[^1]);
        workspace.Perspectives.Open(billing);
        Assert.Equal((all, "1.3*"), (workspace.ColumnDisplay, GetBookmarks(viewer)));

        // The field disappears and its table stays in place, also during an edition.
        workspace.Perspectives.Edit(billing);
        viewer.ClickBookmark("table1.3");
        Assert.Equal(("table1", ""), (viewer.Shown[^1].TableId, GetBookmarks(viewer)));
        workspace.Perspectives.Cancel();
        Assert.Equal("1.3*", GetBookmarks(viewer));
        viewer.ClickBookmark("table1.3");
        Assert.Equal(("table1", ""), (viewer.Shown[^1].TableId, GetBookmarks(viewer)));
        Assert.Empty(Errors);
    }

    [Fact]
    public async Task OnlyTheLastSelectedTableIsShown()
    {
        Exploration.Structure = CreateStructure("Orders", "Customers");
        using var workspace = await OpenAsync(1, true);
        var slow = new TaskCompletionSource<IDatabaseDiagram>();
        Diagrams.Opening = () => slow.Task;
        workspace.Show(workspace.Tables.MatchingTables[0]);
        Diagrams.Opening = null;
        Diagrams.Viewer = new ViewerStub();
        workspace.Show(workspace.Tables.MatchingTables[1]);

        var late = new ViewerStub();
        slow.SetResult(new DatabaseDiagram { Viewer = late });
        Assert.Same(Diagrams.Viewer, workspace.Viewer);
        Assert.Equal("Sales - Orders", workspace.DiagramName);
        Assert.Equal(1, late.DisposeCount);
    }

    [Theory]
    [InlineData("Orders", "Sales - Orders")]
    [InlineData("Products", "Sales", "Table \"Orders\" no longer exists. The entire database is shown.")]
    public async Task AnalysisKeepsTheSelectedTableWhileItExists(string table, string diagramName, params string[] messages)
    {
        Exploration.Structure = CreateStructure("Orders", "Customers");
        using var workspace = await OpenAsync(1, true);
        workspace.Show(workspace.Tables.MatchingTables[1]);

        Exploration.Structure = CreateStructure(table);
        Structure.SetResult(Exploration.Structure);
        await workspace.AnalyzeAsync();

        Assert.Equal(table, GetNames(workspace));
        Assert.Equal(diagramName, workspace.DiagramName);
        Assert.Equal(messages, Errors);
        Assert.Equal(diagramName != "Sales", workspace.Tables.MatchingTables[0].IsSelected);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LargeDatabaseWaitsForAChoice(bool isAnalyzed)
    {
        Exploration.IsLarge = true;
        Exploration.Structure = CreateStructure("Orders", "Customers");
        Structure.SetResult(Exploration.Structure);
        using var workspace = await OpenAsync(1, isAnalyzed);
        await workspace.AnalyzeAsync();
        workspace.Layout = DiagramLayoutEnum.Vertical;
        workspace.ShowTypes = false;

        Assert.Empty(Diagrams.Requested);
        Assert.Equal("2 tables. Choose a table to explore its neighbors, or open the entire database.", workspace.Message);
        Assert.Equal((false, false, false), (workspace.HasSelection, workspace.IsEntireDatabase, workspace.CanSave));
        Assert.Equal((DiagramLayoutEnum.Horizontal, true), (workspace.Layout, workspace.ShowTypes));

        workspace.Show(null);
        Assert.Equal((true, true, ""), (workspace.IsEntireDatabase, workspace.CanSave, workspace.Message));
        await workspace.AnalyzeAsync();
        Assert.True(workspace.IsEntireDatabase);
        Assert.Equal([Exploration.Structure, Exploration.Structure], Diagrams.Requested);
        Assert.Empty(Errors);
    }

    [Fact]
    public async Task MissingTableOfALargeDatabaseDoesNotOpenTheEntireDatabase()
    {
        Exploration.IsLarge = true;
        Exploration.Structure = CreateStructure("Orders", "Customers");
        using var workspace = await OpenAsync(1, true);
        workspace.Show(workspace.Tables.MatchingTables[1]);
        var viewer = (ViewerStub)workspace.Viewer!;

        Exploration.Structure = CreateStructure("Customers");
        Structure.SetResult(Exploration.Structure);
        await workspace.AnalyzeAsync();

        Assert.Equal(["Table \"Orders\" no longer exists. Choose another table."], Errors);
        Assert.Single(Diagrams.Requested);
        Assert.Equal((null, 1, false), (workspace.Viewer, viewer.DisposeCount, workspace.CanSave));
        Assert.StartsWith("1 table. Choose a table", workspace.Message);
    }

    [Fact]
    public async Task FailureOfTheFirstChoiceReturnsToTheInvitation()
    {
        Exploration.IsLarge = true;
        Exploration.Structure = CreateStructure("Orders");
        using var workspace = await OpenAsync(1, true);
        var diagram = new TaskCompletionSource<IDatabaseDiagram>();
        Diagrams.Opening = () => diagram.Task;
        workspace.Show(null);
        Assert.Equal("The diagram is being generated...", workspace.Message);

        diagram.SetException(new InvalidOperationException("Too large."));
        Assert.Equal(["The diagram for \"Sales\" could not be shown: Too large."], Errors);
        Assert.False(workspace.HasSelection);
        Assert.StartsWith("1 table. Choose a table", workspace.Message);
    }

    [Fact]
    public async Task ClickedTableContinuesInTheSameViewer()
    {
        var viewer = await OpenOrdersAsync();
        using var workspace = viewer.Workspace;
        Assert.Equal(["table1", "table2"], viewer.ClickableTables.Order());

        viewer.Click("table2");
        Assert.Equal(("diagram 3", "table2"), Assert.Single(viewer.Shown));
        Assert.Same(viewer, workspace.Viewer);
        Assert.Equal("diagram 3", workspace.Diagram!.Text);
        Assert.Equal(0, viewer.DisposeCount);
        Assert.Equal(["table1", "table2", "table3"], viewer.ClickableTables.Order());

        // A new option draws the same tables in a new viewer.
        var next = new ExplorableViewerStub();
        Diagrams.Viewer = next;
        workspace.ShowTypes = false;
        Assert.Same(next, workspace.Viewer);
        Assert.Equal(1, viewer.DisposeCount);
        Assert.Equal(["table1", "table2", "table3"], next.ClickableTables.Order());

        // The table of the panel folds too, then the panel starts again from it.
        next.Click("table1");
        Assert.Equal(["Table1"], GetVisible(workspace));
        workspace.Show(workspace.Tables.MatchingTables[0]);
        Assert.Equal(["Table1", "Table2"], GetVisible(workspace));
    }

    [Fact]
    public async Task ExpandedTablesRemainAfterAnAnalysis()
    {
        var viewer = await OpenOrdersAsync();
        using var workspace = viewer.Workspace;
        viewer.Click("table2");
        var next = new ExplorableViewerStub();
        Diagrams.Viewer = next;
        Exploration.Structure = CreateChain();
        Structure.SetResult(Exploration.Structure);
        await workspace.AnalyzeAsync();

        Assert.Same(next, workspace.Viewer);
        Assert.Equal(["table1", "table2", "table3"], next.ClickableTables.Order());
        Assert.Empty(Errors);
    }

    [Fact]
    public async Task FailureAfterAClickKeepsTheDiagramAndTheExploration()
    {
        var viewer = await OpenOrdersAsync();
        using var workspace = viewer.Workspace;
        Diagrams.Error = "Too large.";
        viewer.Click("table2");
        Assert.Equal(["The diagram for \"Table1\" could not be shown: Too large."], Errors);
        Assert.Empty(viewer.Shown);

        // The same click expands the table, because the first one was forgotten.
        Diagrams.Error = null;
        viewer.Click("table2");
        Assert.Contains("table3", viewer.ClickableTables);
    }

    [Fact]
    public async Task OnlyTheLastOfTwoQuickClicksIsShown()
    {
        var viewer = await OpenOrdersAsync();
        using var workspace = viewer.Workspace;
        var slow = new TaskCompletionSource<IDatabaseDiagram>();
        Diagrams.Opening = () => slow.Task;
        viewer.Click("table2");
        Diagrams.Opening = null;
        viewer.Click("table3");
        slow.SetResult(new DatabaseDiagram { Text = "late" });

        // The first click still counts: without it, the third table would not be there to click.
        Assert.Equal(("diagram 4", "table3"), Assert.Single(viewer.Shown));
        Assert.Equal(0, viewer.DisposeCount);
    }

    [Fact]
    public async Task ClickIsIgnoredWhileAnotherTableIsBeingDrawn()
    {
        var viewer = await OpenOrdersAsync();
        using var workspace = viewer.Workspace;
        Diagrams.Opening = () => new TaskCompletionSource<IDatabaseDiagram>().Task;
        workspace.Show(workspace.Tables.MatchingTables[2]);
        var count = Diagrams.Requested.Count;
        viewer.Click("table2");
        Assert.Equal(count, Diagrams.Requested.Count);
    }

    [Fact]
    public async Task SavedPerspectiveIsDrawnThenExplored()
    {
        var viewer = await OpenOrdersAsync();
        using var workspace = viewer.Workspace;
        var dragged = new List<string>();
        workspace.TableDragged += table => dragged.Add(table.Name);
        viewer.Drag("table3");
        Assert.Null(viewer.SelectedTables);

        workspace.Perspectives.Start();
        Assert.Empty(viewer.SelectedTables!);
        viewer.Drag("table3");
        viewer.Drag("unknown");
        Assert.Equal(["Table3"], dragged);
        workspace.Perspectives.Add(workspace.Tables.MatchingTables[2]);
        workspace.Perspectives.Add(workspace.Tables.MatchingTables[4]);
        workspace.Perspectives.Add(workspace.Tables.MatchingTables[4]);
        Assert.Equal(["table3", "table5"], viewer.SelectedTables);
        Assert.Equal(["table3", "table5"], viewer.Shown.Select(item => item.TableId));

        // The click still explores, and the outlines remain.
        viewer.Click("table2");
        Assert.Equal(["table3", "table5"], viewer.SelectedTables);

        var next = new ExplorableViewerStub();
        Diagrams.Viewer = next;
        workspace.Perspectives.Name = "Billing";
        await workspace.Perspectives.SaveAsync();

        Assert.Equal("Table3 Table5", Exploration.Explored[^1]);
        Assert.Same(next, workspace.Viewer);
        Assert.Null(next.SelectedTables);
        Assert.Equal(["table3", "table5"], next.ClickableTables.Order());
        Assert.Equal(("Sales - Billing", false), (workspace.DiagramName, workspace.IsEntireDatabase));
        Assert.True(workspace.Perspectives.Items[0].IsSelected);
        Assert.DoesNotContain(workspace.Tables.MatchingTables, table => table.IsSelected);
        next.Click("table3");
        Assert.Single(next.Shown);

        workspace.Show(workspace.Tables.MatchingTables[0]);
        Assert.False(workspace.Perspectives.Items[0].IsSelected);
        Assert.Equal("Sales - Table1", workspace.DiagramName);
        workspace.Perspectives.Open(workspace.Perspectives.Items[0]);
        Assert.Equal("Sales - Billing", workspace.DiagramName);
        Assert.Empty(Errors);
    }

    [Fact]
    public async Task EditedTablesAreAlwaysInTheDiagram()
    {
        var viewer = await OpenOrdersAsync();
        using var workspace = viewer.Workspace;
        var tables = workspace.Tables.MatchingTables;
        workspace.Perspectives.Start();
        Assert.Empty(viewer.Shown);

        // Table2 is already there, so nothing moves. Table5 is not.
        workspace.Perspectives.Add(tables[1]);
        Assert.Empty(viewer.Shown);
        workspace.Perspectives.Add(tables[4]);
        Assert.Equal("table5", Assert.Single(viewer.Shown).TableId);
        Assert.Equal(["Table1", "Table2", "Table5"], GetVisible(workspace));
        Assert.Equal("Sales - Table1", workspace.DiagramName);

        // Another table of the panel and the options keep the list.
        workspace.Show(tables[3]);
        Assert.Equal(["Table2", "Table3", "Table4", "Table5"], GetVisible(workspace));
        workspace.ShowTypes = false;
        Assert.Equal(["Table2", "Table3", "Table4", "Table5"], GetVisible(workspace));

        // Table5 is still a neighbor of Table4. Table2 leaves.
        workspace.Perspectives.Remove(workspace.Perspectives.Tables[1]);
        Assert.Contains("Table5", GetVisible(workspace));
        workspace.Perspectives.Remove(workspace.Perspectives.Tables[0]);
        Assert.Equal(["Table3", "Table4", "Table5"], GetVisible(workspace));

        // What was explored stays after a cancellation.
        workspace.Perspectives.Add(tables[0]);
        workspace.Perspectives.Cancel();
        Assert.Equal(["Table3", "Table4", "Table5"], GetVisible(workspace));
        Assert.Empty(Errors);
    }

    [Fact]
    public async Task ModifiedPerspectiveIsDrawnLiveThenRestored()
    {
        Perspectives.Saved.Add(Factory.CreatePerspective(1, "Billing", [("dbo", "Table1"), ("dbo", "Table3"), ("dbo", "Gone")]));
        var viewer = await OpenOrdersAsync();
        using var workspace = viewer.Workspace;
        var billing = workspace.Perspectives.Items[0];
        workspace.Perspectives.Open(billing);
        var count = Diagrams.Requested.Count;
        workspace.Perspectives.Edit(billing);
        Assert.Equal(count, Diagrams.Requested.Count);
        Assert.Equal(("Sales - Billing", "0 tables, 1 missing"), (workspace.DiagramName, workspace.TableCount));

        workspace.Perspectives.Add(workspace.Tables.MatchingTables[4]);
        workspace.Perspectives.Remove(workspace.Perspectives.Tables[0]);
        Assert.Equal(["Table3", "Table5"], GetVisible(workspace));
        Assert.Equal(("Sales - Billing", "0 tables, 1 missing"), (workspace.DiagramName, workspace.TableCount));

        // The same tables after an analysis, then an empty list, which does not open the entire database.
        Exploration.Structure = CreateChain();
        await AnalyzeAgainAsync(workspace);
        Assert.Equal(["Table3", "Table5"], GetVisible(workspace));
        while (workspace.Perspectives.Tables.Count > 0)
            workspace.Perspectives.Remove(workspace.Perspectives.Tables[0]);
        Assert.Equal((false, null), (workspace.IsEntireDatabase, workspace.Diagram));
        workspace.Perspectives.Add(workspace.Tables.MatchingTables[1]);
        Assert.Equal(["Table2"], GetVisible(workspace));
        Assert.Equal("Sales", workspace.DiagramName);

        workspace.Perspectives.Cancel();
        Assert.Equal(["Table1", "Table3"], GetVisible(workspace));
        Assert.Equal(("Sales - Billing", true), (workspace.DiagramName, billing.IsSelected));
        Assert.Empty(Errors);
    }

    [Fact]
    public async Task PerspectiveOfALargeDatabaseStartsFromAnEmptyPage()
    {
        Exploration.IsLarge = true;
        Exploration.Structure = CreateChain();
        using var workspace = await OpenAsync(1, true);
        workspace.Perspectives.Start();
        Assert.Null(workspace.Diagram);
        workspace.Perspectives.Add(workspace.Tables.MatchingTables[2]);
        Assert.Equal(["Table3"], GetVisible(workspace));
        Assert.NotNull(workspace.Diagram);
        workspace.Perspectives.Cancel();
        Assert.Equal((null, false), (workspace.Diagram, workspace.HasSelection));
        Assert.Empty(Errors);
    }

    [Fact]
    public async Task EntireDatabaseDoesNotMoveDuringACreation()
    {
        Exploration.Structure = CreateChain();
        using var workspace = await OpenAsync(1, true);
        var count = Diagrams.Requested.Count;
        workspace.Perspectives.Start();
        workspace.Perspectives.Add(workspace.Tables.MatchingTables[2]);
        workspace.Perspectives.Cancel();
        Assert.Equal((count, true), (Diagrams.Requested.Count, workspace.IsEntireDatabase));
    }

    private IList<string> GetVisible(WorkspaceViewModel workspace)
    {
        Assert.NotNull(workspace.Diagram);
        return Exploration.Visible;
    }

    [Fact]
    public async Task PerspectiveFollowsTheTablesOfEachAnalysis()
    {
        Perspectives.Saved.Add(Factory.CreatePerspective(1, "Billing", [("dbo", "Orders"), ("dbo", "Lines")]));
        Exploration.Structure = CreateStructure("Orders", "Customers", "Lines");
        using var workspace = await OpenAsync(1, true);
        workspace.Perspectives.Open(workspace.Perspectives.Items[0]);
        Assert.Equal("Orders Lines", Exploration.Explored[^1]);
        Assert.DoesNotContain("missing", workspace.TableCount);

        foreach (var (tables, explored, count) in new[] { ("Orders", "Orders", "0 tables, 1 missing"), ("Lines Orders", "Orders Lines", "0 tables") })
        {
            Exploration.Structure = CreateStructure(tables.Split(' '));
            await AnalyzeAgainAsync(workspace);
            Assert.Equal(explored, Exploration.Explored[^1]);
            Assert.Equal(count, workspace.TableCount);
        }

        Assert.Empty(Errors);
        Exploration.Structure = CreateStructure("Customers");
        await AnalyzeAgainAsync(workspace);
        Assert.True(workspace.IsEntireDatabase);
        Assert.Equal(["No table of the perspective \"Billing\" exists any more. The entire database is shown."], Errors);

        workspace.Perspectives.Open(workspace.Perspectives.Items[0]);
        Assert.Equal("No table of the perspective \"Billing\" exists in this database.", Errors[^1]);
        Assert.True(workspace.IsEntireDatabase);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeletedPerspectiveLeavesTheScreen(bool isLarge)
    {
        Perspectives.Saved.Add(Factory.CreatePerspective(1, "Billing", [("dbo", "Orders")]));
        Perspectives.Saved.Add(Factory.CreatePerspective(2, "Stock", [("dbo", "Lines")]));
        Exploration.Structure = CreateStructure("Orders", "Lines");
        Exploration.IsLarge = isLarge;
        using var workspace = await OpenAsync(1, true);
        workspace.Perspectives.Open(workspace.Perspectives.Items[0]);

        // Another perspective leaves the display alone.
        await workspace.Perspectives.DeleteAsync(workspace.Perspectives.Items[1]);
        Assert.Equal("Sales - Billing", workspace.DiagramName);

        await workspace.Perspectives.DeleteAsync(workspace.Perspectives.Items[0]);
        Assert.Equal((!isLarge, !isLarge, "Sales"), (workspace.IsEntireDatabase, workspace.Diagram is not null, workspace.DiagramName));
        Assert.Equal(isLarge, workspace.Message.StartsWith("2 tables. Choose a table"));
        Assert.Empty(Errors);
    }

    private async Task AnalyzeAgainAsync(WorkspaceViewModel workspace)
    {
        Structure = new TaskCompletionSource<IDatabaseStructure>();
        Structure.SetResult(Exploration.Structure);
        await workspace.AnalyzeAsync();
    }

    // Table1 is referenced by Table2, then Table2 by Table3, and so on. Table1 is shown with Table2.
    private async Task<ExplorableViewerStub> OpenOrdersAsync()
    {
        Exploration.Structure = CreateChain();
        var workspace = await OpenAsync(1, true);
        var viewer = new ExplorableViewerStub { Workspace = workspace };
        Diagrams.Viewer = viewer;
        workspace.Show(workspace.Tables.MatchingTables[0]);
        return viewer;
    }

    // Totals uses Table1 and Names, which uses Table4. Constant uses no table. Nobody knows what Old uses.
    // Import uses Table5 and Totals, and calls Refresh, which uses Table2. Purge uses no known table.
    // GetTotal uses Table3 and Twice, which uses no table.
    internal static IDatabaseStructure CreateChainWithViewsProceduresAndFunctions()
    {
        var factory = new EntityFactory();
        var structure = CreateChain();
        var tables = structure.Schemas[0].Tables;
        var views = new[] { "Totals", "Names", "Constant", "Old" }.Select(name => factory.CreateView("dbo", name, [], null)).ToList();
        views[0].Dependencies = factory.CreateDependencies([tables[0]], [views[1]], [], []);
        views[1].Dependencies = factory.CreateDependencies([tables[3]], [], [], []);
        views[2].Dependencies = factory.CreateDependencies([], [], [], []);
        foreach (var view in views)
            structure.Schemas[0].Views.Add(view);

        var procedures = new[] { "Import", "Refresh", "Purge" }.Select(name => factory.CreateStoredProcedure("dbo", name, [], null)).ToList();
        procedures[0].Dependencies = factory.CreateDependencies([tables[4]], [views[0]], [procedures[1]], []);
        procedures[1].Dependencies = factory.CreateDependencies([tables[1]], [], [], []);
        procedures[2].Dependencies = factory.CreateDependencies([], [], [], []);
        foreach (var procedure in procedures)
            structure.Schemas[0].StoredProcedures.Add(procedure);

        var functions = new[] { "Twice", "GetTotal" }.Select(name => factory.CreateFunction("dbo", name, null)).ToList();
        functions[0].Dependencies = factory.CreateDependencies([], [], [], []);
        functions[1].Dependencies = factory.CreateDependencies([tables[2]], [], [], [functions[0]]);
        foreach (var function in functions)
            structure.Schemas[0].Functions.Add(function);
        return structure;
    }

    private static string GetUsers(WorkspaceViewModel workspace) => string.Join(", ", workspace.Tables.TableUsers!.Rows
        .Select(row => row is TableUserViewModel user ? user.Description : $"[{row}]"));

    [Fact]
    public async Task UsedFieldsNeedAViewAProcedureOrAFunction()
    {
        Exploration.Structure = CreateChainWithViewsProceduresAndFunctions();
        using var workspace = await OpenAsync(1, true);
        var used = workspace.AvailableColumnDisplays.Single(item => item.Display == ColumnDisplayEnum.KeysAndUsedColumns);
        workspace.ColumnDisplay = used;
        Assert.Equal((false, ColumnDisplayEnum.All), (used.IsAvailable, workspace.ColumnDisplay.Display));

        // An analysis of an older version did not search the fields.
        var totals = workspace.Views.Items.Single(item => item.Name == "Totals");
        workspace.ShowTables(totals);
        workspace.ColumnDisplay = used;
        Assert.Equal((true, used, ColumnDisplayEnum.KeysAndUsedColumns), (used.IsAvailable, workspace.ColumnDisplay, Exploration.RequestedColumns[^1]));
        Assert.Contains("Select Analyze", workspace.FieldsNotice);

        // Without source, only the keys stay. The choice comes back with the next source.
        workspace.Show(workspace.Tables.MatchingTables[0]);
        Assert.Equal((ColumnDisplayEnum.Keys, false, ""), (workspace.ColumnDisplay.Display, used.IsAvailable, workspace.FieldsNotice));
        workspace.ShowTables(totals);
        Assert.Equal((used, true), (workspace.ColumnDisplay, used.IsSelected));

        // The new analysis knows the fields of one table.
        Exploration.Structure = CreateChainWithViewsProceduresAndFunctions();
        var (tables, views) = (Exploration.Structure.Schemas[0].Tables, Exploration.Structure.Schemas[0].Views);
        views[0].Dependencies!.UsedColumns.Add(tables[0], []);
        views[1].Dependencies!.UsedColumns.Add(tables[3], null);
        Structure.SetResult(Exploration.Structure);
        await workspace.AnalyzeAsync();
        Assert.Equal("1 table shows all its fields, because the used ones are not all known.", workspace.FieldsNotice);
        views[1].Dependencies!.UsedColumns[tables[3]] = [];
        Assert.Equal((used, ""), (workspace.ColumnDisplay, workspace.FieldsNotice));
        Assert.Empty(Errors);
    }

    [Fact]
    public async Task UsersOfATableTakeThePlaceOfTheTables()
    {
        Exploration.Structure = CreateChainWithViewsProceduresAndFunctions();
        using var workspace = await OpenAsync(1, true);
        Assert.Equal([2, 2, 1, 3, 1], workspace.Tables.MatchingTables.Take(5).Select(table => table.UserCount));
        Assert.Equal(("Used by 3 objects", "Used by 1 object"), (workspace.Tables.MatchingTables[3].UsersText, workspace.Tables.MatchingTables[4].UsersText));
        Assert.Equal("The tables used by 1 object are not known, so some uses may be missing.", workspace.Tables.UsersNotice);

        workspace.Tables.Search = "table4";
        var explored = Exploration.Explored.Count;
        workspace.Tables.ShowUsers(Assert.Single(workspace.Tables.MatchingTables));
        Assert.Equal("Used by Table4", workspace.Tables.TableUsers!.Title);
        Assert.Equal("[Views], Names, Totals, through Names, [Procedures], Import, through Totals", GetUsers(workspace));
        Assert.Equal((explored, true), (Exploration.Explored.Count, workspace.IsEntireDatabase));

        // The list stays when one of its objects is shown, and follows the next analysis.
        var totals = workspace.Tables.TableUsers.Rows.OfType<TableUserViewModel>().First(user => user.Item.Name == "Totals").Item;
        workspace.ShowTables(totals);
        Assert.Equal(("Table1 Table4", true), (Exploration.Explored[^1], totals.IsSelected));
        Exploration.Structure = CreateChainWithViewsProceduresAndFunctions();
        Exploration.Structure.Schemas[0].StoredProcedures.RemoveAt(0);
        Structure.SetResult(Exploration.Structure);
        await workspace.AnalyzeAsync();
        Assert.Equal("[Views], Names, Totals, through Names", GetUsers(workspace));
        Assert.True(workspace.Tables.TableUsers!.Rows.OfType<TableUserViewModel>().Last().Item.IsSelected);

        workspace.Tables.HideUsers();
        Assert.Equal((true, "table4", 1), (workspace.Tables.TableUsers is null, workspace.Tables.Search, workspace.Tables.MatchingTables.Count));

        // Nothing uses the table any more.
        workspace.Tables.ShowUsers(workspace.Tables.MatchingTables[0]);
        Exploration.Structure = CreateChain();
        await workspace.AnalyzeAsync();
        Assert.Equal((true, null, 0), (workspace.Tables.TableUsers is null, workspace.Tables.UsersNotice, workspace.Tables.MatchingTables[0].UserCount));
    }

    [Fact]
    public async Task SqlTextFollowsTheDiagram()
    {
        Exploration.Structure = CreateChainWithViewsProceduresAndFunctions();
        Exploration.Structure.Schemas[0].Views[0].Definition = "CREATE VIEW Totals";
        using var workspace = await OpenAsync(1, true);
        Assert.Equal((null, true, false), (workspace.SqlSource?.Name, workspace.Panels.Tables.IsShown, workspace.Panels.Sql.IsShown));

        var totals = workspace.Views.Items[^1];
        workspace.ShowTables(totals);
        Assert.Equal(("SQL of the view Totals", "CREATE VIEW Totals", null), (workspace.SqlSource!.SqlTitle, workspace.SqlSource.SqlText, workspace.SqlSource.SqlNotice));
        Assert.True(workspace.Panels.Sql.IsShown);
        workspace.ShowTables(workspace.Views.Items[1]);
        Assert.Equal(("", "The SQL text of this view cannot be read."), (workspace.SqlSource.SqlText, workspace.SqlSource.SqlNotice));

        // The choice of the user is kept for the next object.
        workspace.Panels.Toggle(workspace.Panels.Sql);
        workspace.Show(workspace.Tables.MatchingTables[0]);
        Assert.Null(workspace.SqlSource);
        Assert.False(workspace.Panels.Sql.IsAvailable);
        workspace.ShowTables(totals);
        Assert.Equal((true, false), (workspace.Panels.Sql.IsAvailable, workspace.Panels.Sql.IsShown));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ObjectWithoutTableShowsOnlyItsSqlText(bool isLarge)
    {
        Exploration.IsLarge = isLarge;
        Exploration.Structure = CreateChainWithViewsProceduresAndFunctions();
        Exploration.Structure.Schemas[0].Views[2].Definition = "SELECT 1";
        using var workspace = await OpenAsync(1, true);
        var constant = workspace.Views.Items[0];
        workspace.ShowTables(constant);
        Assert.Equal((constant, true, "SELECT 1"), (workspace.SqlSource, constant.IsSelected, workspace.SqlSource!.SqlText));
        Assert.Equal((null, false, false, false), (workspace.Diagram, workspace.CanSave, workspace.HasSelection, workspace.IsEntireDatabase));
        Assert.Equal("This view uses no table of this database.", workspace.Message);
        workspace.ShowTypes = false;
        Assert.Null(workspace.Diagram);

        // The next analysis keeps the object, then finds its tables.
        Exploration.Structure = CreateChainWithViewsProceduresAndFunctions();
        Structure.SetResult(Exploration.Structure);
        await workspace.AnalyzeAsync();
        Assert.Equal(("Constant", null, false), (workspace.SqlSource?.Name, workspace.Diagram, workspace.IsEntireDatabase));
        Exploration.Structure = CreateChainWithViewsProceduresAndFunctions();
        Exploration.Structure.Schemas[0].Views[2].Dependencies!.Tables.Add(Exploration.Structure.Schemas[0].Tables[1]);
        await workspace.AnalyzeAsync();
        Assert.Equal(("Constant", "Table2"), (workspace.SqlSource?.Name, Exploration.Explored[^1]));
        Assert.Empty(Errors);

        // The object disappears.
        workspace.ShowTables(workspace.Views.Items[2]);
        Assert.Equal("Old", workspace.SqlSource!.Name);
        Exploration.Structure = CreateChain();
        await workspace.AnalyzeAsync();
        Assert.Equal((null, !isLarge), (workspace.SqlSource?.Name, workspace.IsEntireDatabase));
        Assert.StartsWith("The view \"Old\" no longer exists", Assert.Single(Errors));
    }

    [Fact]
    public async Task EditedPerspectiveStaysVisibleBesideAnObjectWithoutTable()
    {
        Exploration.Structure = CreateChainWithViewsProceduresAndFunctions();
        using var workspace = await OpenAsync(1, true);
        workspace.Perspectives.Start();
        workspace.ShowTables(workspace.Views.Items[0]);
        Assert.Null(workspace.Diagram);
        workspace.Perspectives.Toggle(workspace.Tables.MatchingTables[0]);
        Assert.Equal(["Table1"], GetVisible(workspace));
        Assert.Equal("Constant", workspace.SqlSource?.Name);
        workspace.ShowTables(workspace.Views.Items[2]);
        Assert.Equal(["Table1"], GetVisible(workspace));
        Assert.Equal("Old", workspace.SqlSource?.Name);
    }

    [Fact]
    public async Task ViewShowsItsTablesThenTheUserExplores()
    {
        var viewer = new ExplorableViewerStub();
        Diagrams.Viewer = viewer;
        Exploration.Structure = CreateChainWithViewsProceduresAndFunctions();
        using var workspace = await OpenAsync(1, true);
        var views = workspace.Views;
        Assert.Equal((true, "The tables used by some views are not known. Select Analyze to read them."), (views.HasItems, views.Notice));
        Assert.Equal("Constant Names Old Totals", string.Join(' ', views.MatchingItems.Select(item => item.Name)));
        Assert.Equal([false, true, false, true], views.MatchingItems.Select(item => item.HasTables));
        Assert.Equal(["This view uses no table of this database.", null, "The tables used by this view are not known. Select Analyze to read them.", null],
            views.MatchingItems.Select(item => item.Notice));
        views.Search = " TOT ";
        var totals = Assert.Single(views.MatchingItems);
        Assert.False(views.HasNoMatch);

        viewer = new ExplorableViewerStub();
        Diagrams.Viewer = viewer;
        workspace.ShowTables(totals);
        Assert.Equal(["Table1", "Table4"], GetVisible(workspace));
        Assert.Equal(("Table1 Table4", true), (Exploration.Explored[^1], totals.IsSelected));
        Assert.Equal(("Sales - Totals", true, false), (workspace.DiagramName, workspace.HasSelection, workspace.IsEntireDatabase));

        viewer.Click("table1");
        Assert.Equal(["Table1", "Table2", "Table4"], GetVisible(workspace));
        workspace.ShowTypes = false;
        Assert.Equal(["Table1", "Table2", "Table4"], GetVisible(workspace));
        workspace.Show(workspace.Tables.MatchingTables[4]);
        Assert.False(totals.IsSelected);

        // A view without known table replaces the diagram with its SQL text.
        views.Search = "";
        Assert.Equal("Sales - Table5", workspace.DiagramName);
        workspace.ShowTables(views.MatchingItems[2]);
        Assert.Equal((null, "Old"), (workspace.Diagram, workspace.SqlSource?.Name));
        views.Search = "unknown";
        Assert.True(views.HasNoMatch);
        Assert.Empty(Errors);
    }

    [Fact]
    public async Task UnreadableViewGivesItsReasonInsteadOfAnotherAnalysis()
    {
        Exploration.Structure = CreateChainWithViewsProceduresAndFunctions();
        var views = Exploration.Structure.Schemas[0].Views;
        views[3].DependenciesError = "no such table: Gone";
        using var workspace = await OpenAsync(1, true);
        Assert.Equal("The tables used by some views cannot be read. Point to a view to see the reason.", workspace.Views.Notice);
        Assert.Equal("The tables used by this view cannot be read. no such table: Gone", workspace.Views.MatchingItems[2].Notice);

        views[3].DependenciesError = null;
        views[3].Dependencies = Factory.CreateDependencies([], [], [], []);
        await AnalyzeAgainAsync(workspace);
        Assert.Null(workspace.Views.Notice);
    }

    [Fact]
    public async Task ChosenViewFollowsTheAnalysis()
    {
        Exploration.Structure = CreateChainWithViewsProceduresAndFunctions();
        using var workspace = await OpenAsync(1, true);
        workspace.ShowTables(workspace.Views.MatchingItems[3]);

        // The same view now uses another table.
        Exploration.Structure = CreateChainWithViewsProceduresAndFunctions();
        var schema = Exploration.Structure.Schemas[0];
        schema.Views[0].Dependencies!.Tables.Add(schema.Tables[4]);
        await AnalyzeAgainAsync(workspace);
        Assert.Equal(["Table1", "Table4", "Table5"], GetVisible(workspace));
        Assert.Equal((true, "Sales - Totals"), (workspace.Views.MatchingItems[3].IsSelected, workspace.DiagramName));
        Assert.Empty(Errors);

        Exploration.Structure = CreateChain();
        await AnalyzeAgainAsync(workspace);
        Assert.Equal((false, true), (workspace.Views.HasItems, workspace.IsEntireDatabase));
        Assert.Equal(["The view \"Totals\" no longer exists, or its tables are not known. The entire database is shown."], Errors);
    }

    [Fact]
    public async Task ProcedureBehavesLikeAView()
    {
        Diagrams.Viewer = new ExplorableViewerStub();
        Exploration.Structure = CreateChainWithViewsProceduresAndFunctions();
        using var workspace = await OpenAsync(1, true);
        var procedures = workspace.StoredProcedures;
        Assert.Equal((true, null), (procedures.HasItems, procedures.Notice));
        Assert.Equal(("Search procedures", "No procedures match your search."), (procedures.SearchLabel, procedures.NoMatchText));
        Assert.Equal(["Import", "Purge", "Refresh"], procedures.MatchingItems.Select(item => item.Name));
        Assert.Equal((false, "No table of this database was found for this procedure."),
            (procedures.MatchingItems[1].HasTables, procedures.MatchingItems[1].Notice));

        workspace.ShowTables(procedures.MatchingItems[0]);
        Assert.Equal(["Table1", "Table2", "Table4", "Table5"], GetVisible(workspace));
        Assert.Equal((true, "Sales - Import"), (procedures.MatchingItems[0].IsSelected, workspace.DiagramName));

        workspace.Perspectives.Start();
        workspace.Perspectives.Toggle(procedures.MatchingItems[0]);
        Assert.Equal((true, true, 4), (procedures.MatchingItems[0].IsAdded, procedures.MatchingItems[2].IsAdded, workspace.Perspectives.Tables.Count));
        workspace.Perspectives.Cancel();

        // A view with the same name is another object.
        Exploration.Structure = CreateChainWithViewsProceduresAndFunctions();
        Exploration.Structure.Schemas[0].Views[2].Name = "Import";
        Exploration.Structure.Schemas[0].StoredProcedures[1].Dependencies = null;
        await AnalyzeAgainAsync(workspace);
        Assert.Equal("The tables used by some procedures are not known. Select Analyze to read them.", procedures.Notice);
        Assert.Equal(["The procedure \"Import\" no longer exists, or its tables are not known. The entire database is shown."], Errors);

        Exploration.Structure = CreateChain();
        await AnalyzeAgainAsync(workspace);
        Assert.False(procedures.HasItems);
    }

    [Fact]
    public async Task FunctionBehavesLikeAView()
    {
        Diagrams.Viewer = new ExplorableViewerStub();
        Exploration.Structure = CreateChainWithViewsProceduresAndFunctions();
        using var workspace = await OpenAsync(1, true);
        var functions = workspace.Functions;
        Assert.Equal((true, null), (functions.HasItems, functions.Notice));
        Assert.Equal(("Search functions", "No functions match your search."), (functions.SearchLabel, functions.NoMatchText));
        Assert.Equal(["GetTotal", "Twice"], functions.MatchingItems.Select(item => item.Name));
        Assert.Equal((false, "No table of this database was found for this function."),
            (functions.MatchingItems[1].HasTables, functions.MatchingItems[1].Notice));

        workspace.ShowTables(functions.MatchingItems[0]);
        Assert.Equal(["Table3"], GetVisible(workspace));
        Assert.Equal((true, "Sales - GetTotal"), (functions.MatchingItems[0].IsSelected, workspace.DiagramName));

        workspace.Perspectives.Start();
        workspace.Perspectives.Toggle(functions.MatchingItems[0]);
        Assert.Equal((true, 1), (functions.MatchingItems[0].IsAdded, workspace.Perspectives.Tables.Count));
        workspace.Perspectives.Cancel();

        // A procedure with the same name is another object.
        Exploration.Structure = CreateChainWithViewsProceduresAndFunctions();
        Exploration.Structure.Schemas[0].StoredProcedures[1].Name = "GetTotal";
        await AnalyzeAgainAsync(workspace);
        Assert.Equal(["Table3"], GetVisible(workspace));
        Assert.True(functions.MatchingItems[0].IsSelected);

        Exploration.Structure = CreateChain();
        await AnalyzeAgainAsync(workspace);
        Assert.Equal(["The function \"GetTotal\" no longer exists, or its tables are not known. The entire database is shown."], Errors);
        Assert.False(functions.HasItems);
    }

    [Fact]
    public async Task ViewAddsAllItsTablesToThePerspective()
    {
        var viewer = new ExplorableViewerStub();
        Diagrams.Viewer = viewer;
        Exploration.IsLarge = true;
        Exploration.Structure = CreateChainWithViewsProceduresAndFunctions();
        using var workspace = await OpenAsync(1, true);
        var (constant, names, old, totals) = (workspace.Views.MatchingItems[0], workspace.Views.MatchingItems[1],
            workspace.Views.MatchingItems[2], workspace.Views.MatchingItems[3]);
        Assert.False(totals.CanAdd);
        workspace.Perspectives.Start();
        Assert.Equal((false, true, false, true), (constant.CanAdd, names.CanAdd, old.CanAdd, totals.CanAdd));

        // Table4 is already added, so only Table1 is new.
        workspace.Perspectives.Toggle(names);
        Assert.Equal((true, false, false, true), (names.IsAdded, names.CanAdd, totals.IsAdded, totals.CanAdd));
        workspace.Perspectives.Toggle(totals);
        Assert.Equal((true, false), (totals.IsAdded, totals.CanAdd));
        Assert.Equal(["Table4", "Table1"], workspace.Perspectives.Tables.Select(table => table.TableName));
        Assert.Equal(["Table1", "Table4"], GetVisible(workspace));

        // The tables of the perspective stay while another view is shown.
        workspace.Perspectives.Remove(workspace.Perspectives.Tables[0]);
        Assert.Equal((false, true), (totals.IsAdded, totals.CanAdd));
        workspace.ShowTables(names);
        Assert.Equal(["Table1", "Table4"], GetVisible(workspace));
        Assert.Equal(["table1"], viewer.SelectedTables);

        // The check mark removes the tables of the view.
        workspace.Perspectives.Toggle(totals);
        workspace.Perspectives.Toggle(totals);
        Assert.Empty(workspace.Perspectives.Tables);
        workspace.Perspectives.Cancel();
        Assert.Equal((false, false), (totals.CanAdd, totals.IsAdded));
        Assert.Equal("Sales - Names", workspace.DiagramName);
        Assert.Empty(Errors);
    }

    private static IDatabaseStructure CreateChain()
    {
        var structure = CreateStructure("Table1", "Table2", "Table3", "Table4", "Table5");
        var tables = structure.Schemas[0].Tables;
        foreach (var (target, source) in tables.Zip(tables.Skip(1)))
            source.ForeignKeys.Add(new EntityFactory().CreateForeignKey("key", target, []));
        return structure;
    }

    private sealed class ExplorableViewerStub : IExplorableViewer, IMarkableViewer, IDisposable
    {
        public IDictionary<ColumnMarkEnum, IDictionary<string, bool>> ColumnMarks { get; set; } = new Dictionary<ColumnMarkEnum, IDictionary<string, bool>>();
        private Action<ColumnMarkEnum, string>? _markClicked;
        private Action<string>? _tableClicked;

        // A test can use this viewer for several diagrams. The real ones are new, so only the last subscription counts.
        public event Action<ColumnMarkEnum, string>? MarkClicked
        {
            add => _markClicked = value;
            remove => _markClicked = null;
        }

        public event Action<string>? TableClicked
        {
            add => _tableClicked = value;
            remove => _tableClicked = null;
        }

        public void ClickStar(string columnId) => _markClicked?.Invoke(ColumnMarkEnum.Favorite, columnId);
        public void ClickBookmark(string columnId) => _markClicked?.Invoke(ColumnMarkEnum.PerspectiveFavorite, columnId);

        public WorkspaceViewModel Workspace { get; set; } = null!;
        public IList<string> ClickableTables { get; set; } = [];
        public IList<(string Diagram, string TableId)> Shown { get; set; } = [];
        public int DisposeCount { get; set; }

        public IList<string>? SelectedTables { get; set; }

        public event Action<string>? TableDragged;

        public void Drag(string tableId) => TableDragged?.Invoke(tableId);

        public void Click(string tableId) => _tableClicked?.Invoke(tableId);
        public void Show(string diagram, string tableId) => Shown.Add((diagram, tableId));
        public void Dispose() => DisposeCount++;
    }

    private DisplaySettingsViewModelTests.RepositoryStub Models { get; set; } = new();

    [Fact]
    public async Task LookOfTheDiagramsReturnsAtTheNextOpening()
    {
        var sales = Models.Add(1, "Sales");
        Exploration.Structure = CreateStructure("Orders", "Customers");
        using (var workspace = await OpenAsync(1, true))
        {
            Assert.Empty(Models.Settings);
            workspace.Layout = DiagramLayoutEnum.Vertical;
            workspace.ShowTypes = false;
            workspace.ColumnDisplay = workspace.AvailableColumnDisplays[1];

            // A choice that cannot be drawn is not kept.
            Diagrams.Error = "Too large.";
            workspace.Layout = DiagramLayoutEnum.Horizontal;
            Diagrams.Error = null;
        }

        using var reopened = await OpenAsync(1, true);
        Assert.Equal((DiagramLayoutEnum.Vertical, false, ColumnDisplayEnum.Keys), (reopened.Layout, reopened.ShowTypes, reopened.ColumnDisplay.Display));
        Assert.Equal((DiagramLayoutEnum.Vertical, false), (Diagrams.RequestedOptions[^1].Layout, Diagrams.RequestedOptions[^1].ShowTypes));
        Assert.Single(Models.Settings);
    }

    [Fact]
    public async Task OtherDisplaySettingsReplaceThePerspectivesAndTheLook()
    {
        var sales = Models.Add(1, "Sales");
        Models.Add(2, "Archives");
        Models.Settings[2] = Factory.CreateDisplaySettings(DiagramLayoutEnum.Vertical, false, [], ColumnDisplayEnum.None);
        Exploration.Structure = CreateStructure("Orders", "Customers");
        Perspectives.Saved.Add(Factory.CreatePerspective(1, "Billing", [("dbo", "Orders")]));
        using var workspace = await OpenAsync(1, true);
        workspace.Perspectives.Edit(workspace.Perspectives.Items[0]);

        Perspectives.Saved.Clear();
        Perspectives.Saved.Add(Factory.CreatePerspective(2, "Stock", [("dbo", "Customers")]));
        await Models.UseAsync(sales, Models.Models[1]);
        await workspace.RenewDisplayAsync();

        Assert.Equal((false, "Stock"), (workspace.Perspectives.IsEditing, Assert.Single(workspace.Perspectives.Items).Name));
        Assert.Equal((true, DiagramLayoutEnum.Vertical, false, ColumnDisplayEnum.None),
            (workspace.IsEntireDatabase, workspace.Layout, workspace.ShowTypes, workspace.ColumnDisplay.Display));
        Assert.Contains("It will also disappear from \"Archives\".", (await workspace.Perspectives.GetDeleteQuestionAsync(workspace.Perspectives.Items[0])).Question);
        Assert.Empty(Errors);
    }

    [Fact]
    public async Task UnreadableStructureIsExplained()
    {
        Exploration.Error = "The database is locked.";
        using var workspace = new WorkspaceViewModel(CreateDatabase(1), true, Analysis,
            new DiagramService(Exploration, Diagrams, new DiagramServiceTests.StorageStub(), Favorites, Status), new PerspectivesViewModelTests.ServiceStub(Perspectives), new DisplaySettingsViewModelTests.RepositoryStub().CreateService(), Status);
        Assert.Equal("The database is locked.", await workspace.OpenAsync());
        Assert.False(workspace.HasStructure);
        Assert.Empty(Diagrams.Requested);
    }

    internal static IDatabaseStructure CreateStructure(params string[] tables)
    {
        var factory = new EntityFactory();
        return factory.CreateDatabaseStructure([factory.CreateSchema(null, "dbo",
            [.. tables.Select(name => factory.CreateTable("dbo", name, [], null, []))], [], [], [])]);
    }

    private static string GetNames(WorkspaceViewModel workspace) => string.Join(' ', workspace.Tables.MatchingTables.Select(item => item.Name));

    private IDatabase CreateDatabase(int id) =>
        Factory.CreateDatabase(id, "Sales", null, null, null, Factory.CreateDatabaseStructure([]));

    private async Task<WorkspaceViewModel> OpenAsync(int id, bool isAnalyzed)
    {
        var workspace = new WorkspaceViewModel(CreateDatabase(id), isAnalyzed, Analysis,
            new DiagramService(Exploration, Diagrams, new DiagramServiceTests.StorageStub(), Favorites, Status), new PerspectivesViewModelTests.ServiceStub(Perspectives), Models.CreateService(), Status);
        workspace.DiagramFailed += Errors.Add;
        Assert.Null(await workspace.OpenAsync());
        return workspace;
    }

    internal sealed class ViewerStub : IDisposable
    {
        public int DisposeCount { get; set; }

        public void Dispose() => DisposeCount++;
    }
}
