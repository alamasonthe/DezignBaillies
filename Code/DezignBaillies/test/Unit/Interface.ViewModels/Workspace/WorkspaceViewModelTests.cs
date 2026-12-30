using DezignBaillies.Application;
using DezignBaillies.Application.Diagrams;
using DezignBaillies.Application.Structure;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.Services;
using DezignBaillies.ViewModels.Workspace;
using TestSupport;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public sealed class WorkspaceViewModelTests : IDisposable
{
    private EntityFactory Factory { get; set; } = new();
    private StatusService Status { get; set; } = new();
    private DatabaseStructureServiceStub Structures { get; set; }
    private DatabaseDiagramServiceStub Diagrams { get; set; } = new() { Viewer = new ViewerStub() };
    private DiagramContentServiceStub Contents { get; set; } = new();
    private DefaultDisplayServiceStub Defaults { get; set; } = new();
    private TaskCompletionSource<IDatabaseStructure> Structure { get; set; } = new();
    private AnalysisService Analysis { get; set; }
    private PerspectiveRepositoryStub Perspectives { get; set; } = new();
    private FavoriteServiceStub Favorites { get; set; } = new();
    private IList<string> Errors { get; set; } = [];

    public WorkspaceViewModelTests()
    {
        Structures = new DatabaseStructureServiceStub { Analysis = () => Structure.Task };
        Analysis = new AnalysisService(Structures, Status);
    }

    public void Dispose() => Analysis.Dispose();

    [Fact]
    public async Task NewDiagramReplacesThePreviousOneOnlyWhenItIsReady()
    {
        using var workspace = await OpenAsync(1, true);
        var first = (ViewerStub)Diagrams.Viewer;
        Assert.Same(first, workspace.Diagram.Viewer);

        var second = new ViewerStub();
        Diagrams.Viewer = second;
        var analysis = workspace.AnalyzeAsync();
        Assert.False(workspace.CanAnalyze);
        Assert.Same(first, workspace.Diagram.Viewer);

        Structure.SetResult(Factory.CreateDatabaseStructure([]));
        await analysis;

        Assert.True(workspace.CanAnalyze);
        Assert.Same(second, workspace.Diagram.Viewer);
        Assert.Equal(1, first.DisposeCount);
        Assert.Equal(0, second.DisposeCount);
        Assert.Empty(Errors);
    }

    [Fact]
    public async Task FailureKeepsThePreviousDiagram()
    {
        using var workspace = await OpenAsync(1, true);
        var viewer = workspace.Diagram.Viewer;
        Structure.SetException(new InvalidOperationException("Unreadable."));

        await workspace.AnalyzeAsync();

        Assert.True(workspace.CanAnalyze);
        Assert.Same(viewer, workspace.Diagram.Viewer);
        Assert.Single(Diagrams.Requested);
        Assert.Empty(Errors);
    }

    [Fact]
    public async Task FailureOfTheDiagramAfterAnAnalysisIsExplained()
    {
        using var workspace = await OpenAsync(1, true);
        var viewer = workspace.Diagram.Viewer;
        Diagrams.Error = "No viewer.";
        Structure.SetResult(Factory.CreateDatabaseStructure([]));

        await workspace.AnalyzeAsync();

        Assert.Same(viewer, workspace.Diagram.Viewer);
        Assert.Equal(["Database \"Sales\" was analyzed, but its new diagram could not be shown: No viewer."], Errors);
    }

    [Fact]
    public async Task DatabaseWithoutStructureIsOpenedThenAnalyzed()
    {
        using var workspace = await OpenAsync(1, false);
        Assert.Empty(Diagrams.Requested);
        Assert.Null(workspace.Diagram.Viewer);
        Assert.Contains("Select Analyze", workspace.Message);

        var analysis = workspace.AnalyzeAsync();
        Assert.Contains("being analyzed", workspace.Message);
        Structure.SetResult(Factory.CreateDatabaseStructure([]));
        await analysis;

        Assert.Same(Diagrams.Viewer, workspace.Diagram.Viewer);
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
        Assert.NotNull(workspace.Diagram.Viewer);
        Assert.Null(other.Diagram.Viewer);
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

        Assert.Null(workspace.Diagram.Viewer);
        Assert.Equal(1, first.DisposeCount);
        Assert.Equal(1, late.DisposeCount);

        await Analysis.AnalyzeAsync(CreateDatabase(1));
        Assert.Equal(2, Diagrams.Requested.Count);
    }

    [Fact]
    public async Task TablesAreSortedAndSearched()
    {
        Structures.Saved = SampleStructures.CreateStructure("orders", "Customers", "Countries");
        using var workspace = await OpenAsync(1, true);
        Assert.Equal("Countries Customers orders", GetNames(workspace));

        workspace.Selection.Tables.Search = " ORD ";
        Assert.Equal("orders", GetNames(workspace));
        Assert.False(workspace.Selection.Tables.HasNoMatch);
        workspace.Selection.Tables.Search = "unknown";
        Assert.True(workspace.Selection.Tables.HasNoMatch);
    }

    [Fact]
    public async Task SchemaIsShownWhenThereAreSeveral()
    {
        Structures.Saved = Factory.CreateDatabaseStructure([
            .. SampleStructures.CreateStructure("Orders").Schemas, Factory.CreateSchema(null, "empty", [], [], [], [])]);
        using var single = await OpenAsync(1, true);
        Assert.Equal("Orders", GetNames(single));

        Structures.Saved.Schemas[1].Tables.Add(Factory.CreateTable("empty", "Orders", [], null, []));
        using var several = await OpenAsync(1, true);
        Assert.Equal("dbo.Orders empty.Orders", GetNames(several));
    }

    [Fact]
    public async Task SelectedTableReplacesTheDiagramThenTheEntireDatabaseReturns()
    {
        Structures.Saved = SampleStructures.CreateStructure("Orders", "Customers");
        using var workspace = await OpenAsync(1, true);
        Assert.True(workspace.Selection.IsEntireDatabase);
        Assert.Equal("Sales", workspace.Diagram.Name);

        var orders = workspace.Selection.Tables.MatchingTables[1];
        workspace.Selection.Show(orders);
        Assert.True(orders.IsSelected);
        Assert.False(workspace.Selection.IsEntireDatabase);
        Assert.Equal("Sales - Orders", workspace.Diagram.Name);

        workspace.Selection.Show(null);
        Assert.False(orders.IsSelected);
        Assert.Equal("Sales", workspace.Diagram.Name);
        Assert.Equal([Structures.Saved, Contents.Neighborhood, Structures.Saved], Diagrams.Requested);
    }

    [Fact]
    public async Task FailureReturnsToTheShownTable()
    {
        Structures.Saved = SampleStructures.CreateStructure("Orders", "Customers");
        using var workspace = await OpenAsync(1, true);
        workspace.Selection.Show(workspace.Selection.Tables.MatchingTables[0]);
        Diagrams.Error = "Too large.";
        workspace.Selection.Show(workspace.Selection.Tables.MatchingTables[1]);

        Assert.Equal(["The diagram for \"Orders\" could not be shown: Too large."], Errors);
        Assert.Equal((true, false), (workspace.Selection.Tables.MatchingTables[0].IsSelected, workspace.Selection.Tables.MatchingTables[1].IsSelected));
        Assert.Equal("Sales - Customers", workspace.Diagram.Name);
    }

    [Fact]
    public async Task OptionsStartWithTheSettingsAndRenewTheDiagramWithoutAnalysis()
    {
        Diagrams.DefaultOptions = new DiagramOptions { Layout = DiagramLayoutEnum.Vertical };
        Structures.Saved = SampleStructures.CreateStructure("Orders", "Customers");
        using var workspace = await OpenAsync(1, true);
        Assert.Equal((DiagramLayoutEnum.Vertical, true), (workspace.Options.Layout, workspace.Options.ShowTypes));

        workspace.Options.Layout = DiagramLayoutEnum.Horizontal;
        workspace.Selection.Show(workspace.Selection.Tables.MatchingTables[1]);
        workspace.Options.ShowTypes = false;
        workspace.Options.ShowTypes = false;
        Assert.Equal([(DiagramLayoutEnum.Vertical, true), (DiagramLayoutEnum.Horizontal, true), (DiagramLayoutEnum.Horizontal, true), (DiagramLayoutEnum.Horizontal, false)],
            Diagrams.RequestedOptions.Select(options => (options.Layout, options.ShowTypes)));
        Assert.Equal(["Orders", "Orders"], Contents.Explored);

        Diagrams.Error = "Too large.";
        workspace.Options.ShowTypes = true;
        Assert.False(workspace.Options.ShowTypes);
        Assert.Equal(["The diagram for \"Orders\" could not be shown: Too large."], Errors);

        Diagrams.Error = null;
        Structure.SetResult(Structures.Saved);
        await workspace.AnalyzeAsync();
        Assert.Equal((DiagramLayoutEnum.Horizontal, false), (Diagrams.RequestedOptions[^1].Layout, Diagrams.RequestedOptions[^1].ShowTypes));
    }

    [Fact]
    public async Task ShownFieldsStartWithTheSettingsAndStayAfterAnAnalysis()
    {
        Defaults.DefaultColumns = ColumnDisplayEnum.None;
        Structures.Saved = SampleStructures.CreateStructure("Orders", "Customers");
        using var workspace = await OpenAsync(1, true);
        var (all, none) = (workspace.Options.AvailableColumnDisplays[0], workspace.Options.AvailableColumnDisplays[^1]);
        Assert.Equal((none, true, false), (workspace.Options.ColumnDisplay, none.IsSelected, all.IsSelected));

        workspace.Options.ColumnDisplay = none;
        Assert.Equal([ColumnDisplayEnum.None], Contents.RequestedColumns);

        Diagrams.Error = "Too large.";
        workspace.Options.ColumnDisplay = all;
        Assert.Equal((none, true, false), (workspace.Options.ColumnDisplay, none.IsSelected, all.IsSelected));
        Assert.Single(Errors);

        Diagrams.Error = null;
        workspace.Options.ColumnDisplay = all;
        workspace.Options.ColumnDisplay = none;
        Structure.SetResult(Structures.Saved);
        await workspace.AnalyzeAsync();
        Assert.Equal((none, ColumnDisplayEnum.None), (workspace.Options.ColumnDisplay, Contents.RequestedColumns[^1]));
    }

    [Fact]
    public async Task StarChangesTheFavoriteWithoutANewDiagram()
    {
        using var workspace = await OpenFavoritesAsync();
        var viewer = (ExplorableViewerStub)workspace.Diagram.Viewer!;
        Assert.True(workspace.Favorites.CanShowFavorites && workspace.Options.ShowFavorites);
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
        Defaults.DefaultColumns = ColumnDisplayEnum.KeysAndFavorites;
        using var workspace = await OpenFavoritesAsync();
        var viewer = (ExplorableViewerStub)workspace.Diagram.Viewer!;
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
        Assert.Same(viewer, workspace.Diagram.Viewer);
    }

    [Fact]
    public async Task FavoritesStayAfterAnAnalysisAndTheirStarsCanBeHidden()
    {
        using var workspace = await OpenFavoritesAsync();
        ((ExplorableViewerStub)workspace.Diagram.Viewer!).ClickStar("table1.3");
        Structure.SetResult(Structures.Saved = CreateFavorites("Added", "Date", "Comment"));
        await workspace.AnalyzeAsync();
        Assert.Equal([("table1.2", false), ("table1.3", false), ("table1.4", true)], GetStars((ExplorableViewerStub)workspace.Diagram.Viewer!));

        workspace.Options.ShowFavorites = false;
        Assert.Empty(((ExplorableViewerStub)workspace.Diagram.Viewer!).ColumnMarks);
        Assert.DoesNotContain(ColumnMarkEnum.Favorite, Diagrams.RequestedOptions[^1].Marks);

        // The choice of the option stays while the stars have no place.
        workspace.Options.ShowFavorites = true;
        workspace.Options.ColumnDisplay = workspace.Options.AvailableColumnDisplays[^1];
        Assert.Equal((false, true), (workspace.Favorites.CanShowFavorites, workspace.Options.ShowFavorites));
        workspace.Options.ColumnDisplay = workspace.Options.AvailableColumnDisplays[0];
        Diagrams.Viewer = new ViewerStub();
        workspace.Options.ShowTypes = false;
        Assert.False(workspace.Favorites.CanShowFavorites);
    }

    [Fact]
    public async Task UnreadableFavoritesAreExplainedAndHaveNoStar()
    {
        Favorites.Error = "The table is missing.";
        using var workspace = await OpenFavoritesAsync();
        Assert.Equal(["The favorites could not be read: The table is missing."], Errors);
        Assert.False(workspace.Favorites.CanShowFavorites);
        Assert.Empty(((ExplorableViewerStub)workspace.Diagram.Viewer!).ColumnMarks);

        Favorites.Error = null;
        Structure.SetResult(CreateFavorites("Date", "Comment"));
        await workspace.AnalyzeAsync();
        Assert.True(workspace.Favorites.CanShowFavorites);
    }

    private async Task<WorkspaceViewModel> OpenFavoritesAsync()
    {
        Structures.Saved = CreateFavorites("Date", "Comment");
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
        Structures.Saved = structure;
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
        Assert.Equal((true, false, true, ""), (workspace.Favorites.CanShowFavorites, workspace.Favorites.CanShowPerspectiveFavorites, workspace.Options.ShowPerspectiveFavorites, GetBookmarks(viewer)));
        viewer.ClickBookmark("table1.2");

        workspace.Selection.Perspectives.Open(workspace.Selection.Perspectives.Items[0]);
        Assert.Equal((true, "1.2 1.3"), (workspace.Favorites.CanShowPerspectiveFavorites, GetBookmarks(viewer)));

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
        workspace.Options.ShowFavorites = false;
        Assert.Equal(("1.2 1.3*", 0), (GetBookmarks(viewer), GetStars(viewer).Count()));
        workspace.Options.ShowFavorites = true;
        workspace.Options.ShowPerspectiveFavorites = false;
        Assert.Equal(("", 3), (GetBookmarks(viewer), GetStars(viewer).Count()));
        workspace.Selection.Show(null);
        Assert.Equal((false, false), (workspace.Favorites.CanShowPerspectiveFavorites, workspace.Options.ShowPerspectiveFavorites));
    }

    [Fact]
    public async Task BookmarksFollowTheEditedTables()
    {
        var viewer = await OpenBillingAsync();
        using var workspace = viewer.Workspace;
        var perspectives = workspace.Selection.Perspectives;

        // The entire database is shown during the creation.
        perspectives.Start();
        Assert.Equal((true, ""), (workspace.Favorites.CanShowPerspectiveFavorites, GetBookmarks(viewer)));
        perspectives.Add(workspace.Selection.Tables.MatchingTables[0]);
        Assert.Equal("2.2", GetBookmarks(viewer));
        perspectives.Add(workspace.Selection.Tables.MatchingTables[1]);
        Assert.Equal("1.2 1.3 2.2", GetBookmarks(viewer));
        var count = Diagrams.Requested.Count;
        viewer.ClickBookmark("table2.2");
        viewer.ClickBookmark("table1.2");
        Assert.Equal("1.2* 1.3 2.2*", GetBookmarks(viewer));

        // The favorite of a removed table waits for its return.
        perspectives.Remove(perspectives.Tables[0]);
        Assert.Equal("1.2* 1.3", GetBookmarks(viewer));
        viewer.ClickBookmark("table2.2");
        perspectives.Add(workspace.Selection.Tables.MatchingTables[0]);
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
        var (favorites, all) = (workspace.Options.AvailableColumnDisplays[2], workspace.Options.AvailableColumnDisplays[3]);
        workspace.Options.ColumnDisplay = all;
        Assert.Equal((false, ColumnDisplayEnum.All), (all.IsAvailable, workspace.Options.ColumnDisplay.Display));

        var billing = workspace.Selection.Perspectives.Items[0];
        workspace.Selection.Perspectives.Open(billing);
        viewer.ClickBookmark("table1.3");
        workspace.Options.ColumnDisplay = all;
        Assert.Equal((true, true, "1.3*"), (all.IsAvailable, all.IsSelected, GetBookmarks(viewer)));

        // Without perspective, only its favorites disappear. The choice comes back with it.
        workspace.Selection.Show(null);
        Assert.Equal((favorites, true, false, false), (workspace.Options.ColumnDisplay, favorites.IsSelected, all.IsSelected, all.IsAvailable));
        Assert.Equal(ColumnDisplayEnum.KeysAndFavorites, Contents.RequestedColumns[^1]);
        workspace.Selection.Perspectives.Open(billing);
        Assert.Equal((all, "1.3*"), (workspace.Options.ColumnDisplay, GetBookmarks(viewer)));

        // The field disappears and its table stays in place, also during an edition.
        workspace.Selection.Perspectives.Edit(billing);
        viewer.ClickBookmark("table1.3");
        Assert.Equal(("table1", ""), (viewer.Shown[^1].TableId, GetBookmarks(viewer)));
        workspace.Selection.Perspectives.Cancel();
        Assert.Equal("1.3*", GetBookmarks(viewer));
        viewer.ClickBookmark("table1.3");
        Assert.Equal(("table1", ""), (viewer.Shown[^1].TableId, GetBookmarks(viewer)));
        Assert.Empty(Errors);
    }

    [Fact]
    public async Task OnlyTheLastSelectedTableIsShown()
    {
        Structures.Saved = SampleStructures.CreateStructure("Orders", "Customers");
        using var workspace = await OpenAsync(1, true);
        var slow = new TaskCompletionSource<IDatabaseDiagram>();
        Diagrams.Opening = () => slow.Task;
        workspace.Selection.Show(workspace.Selection.Tables.MatchingTables[0]);
        Diagrams.Opening = null;
        Diagrams.Viewer = new ViewerStub();
        workspace.Selection.Show(workspace.Selection.Tables.MatchingTables[1]);

        var late = new ViewerStub();
        slow.SetResult(new DatabaseDiagram { Viewer = late });
        Assert.Same(Diagrams.Viewer, workspace.Diagram.Viewer);
        Assert.Equal("Sales - Orders", workspace.Diagram.Name);
        Assert.Equal(1, late.DisposeCount);
    }

    [Theory]
    [InlineData("Orders", "Sales - Orders")]
    [InlineData("Products", "Sales", "Table \"Orders\" no longer exists. The entire database is shown.")]
    public async Task AnalysisKeepsTheSelectedTableWhileItExists(string table, string diagramName, params string[] messages)
    {
        Structures.Saved = SampleStructures.CreateStructure("Orders", "Customers");
        using var workspace = await OpenAsync(1, true);
        workspace.Selection.Show(workspace.Selection.Tables.MatchingTables[1]);

        Structures.Saved = SampleStructures.CreateStructure(table);
        Structure.SetResult(Structures.Saved);
        await workspace.AnalyzeAsync();

        Assert.Equal(table, GetNames(workspace));
        Assert.Equal(diagramName, workspace.Diagram.Name);
        Assert.Equal(messages, Errors);
        Assert.Equal(diagramName != "Sales", workspace.Selection.Tables.MatchingTables[0].IsSelected);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LargeDatabaseWaitsForAChoice(bool isAnalyzed)
    {
        Defaults.IsLarge = true;
        Structures.Saved = SampleStructures.CreateStructure("Orders", "Customers");
        Structure.SetResult(Structures.Saved);
        using var workspace = await OpenAsync(1, isAnalyzed);
        await workspace.AnalyzeAsync();
        workspace.Options.Layout = DiagramLayoutEnum.Vertical;
        workspace.Options.ShowTypes = false;

        Assert.Empty(Diagrams.Requested);
        Assert.Equal("2 tables. Choose a table to explore its neighbors, or open the entire database.", workspace.Message);
        Assert.Equal((false, false, false), (workspace.Selection.HasSelection, workspace.Selection.IsEntireDatabase, workspace.Diagram.CanSave));
        Assert.Equal((DiagramLayoutEnum.Horizontal, true), (workspace.Options.Layout, workspace.Options.ShowTypes));

        workspace.Selection.Show(null);
        Assert.Equal((true, true, ""), (workspace.Selection.IsEntireDatabase, workspace.Diagram.CanSave, workspace.Message));
        await workspace.AnalyzeAsync();
        Assert.True(workspace.Selection.IsEntireDatabase);
        Assert.Equal([Structures.Saved, Structures.Saved], Diagrams.Requested);
        Assert.Empty(Errors);
    }

    [Fact]
    public async Task MissingTableOfALargeDatabaseDoesNotOpenTheEntireDatabase()
    {
        Defaults.IsLarge = true;
        Structures.Saved = SampleStructures.CreateStructure("Orders", "Customers");
        using var workspace = await OpenAsync(1, true);
        workspace.Selection.Show(workspace.Selection.Tables.MatchingTables[1]);
        var viewer = (ViewerStub)workspace.Diagram.Viewer!;

        Structures.Saved = SampleStructures.CreateStructure("Customers");
        Structure.SetResult(Structures.Saved);
        await workspace.AnalyzeAsync();

        Assert.Equal(["Table \"Orders\" no longer exists. Choose another table."], Errors);
        Assert.Single(Diagrams.Requested);
        Assert.Equal((null, 1, false), (workspace.Diagram.Viewer, viewer.DisposeCount, workspace.Diagram.CanSave));
        Assert.StartsWith("1 table. Choose a table", workspace.Message);
    }

    [Fact]
    public async Task FailureOfTheFirstChoiceReturnsToTheInvitation()
    {
        Defaults.IsLarge = true;
        Structures.Saved = SampleStructures.CreateStructure("Orders");
        using var workspace = await OpenAsync(1, true);
        var diagram = new TaskCompletionSource<IDatabaseDiagram>();
        Diagrams.Opening = () => diagram.Task;
        workspace.Selection.Show(null);
        Assert.Equal("The diagram is being generated...", workspace.Message);

        diagram.SetException(new InvalidOperationException("Too large."));
        Assert.Equal(["The diagram for \"Sales\" could not be shown: Too large."], Errors);
        Assert.False(workspace.Selection.HasSelection);
        Assert.StartsWith("1 table. Choose a table", workspace.Message);
    }

    [Fact]
    public async Task ClickedTableContinuesInTheSameViewer()
    {
        var viewer = await OpenOrdersAsync();
        using var workspace = viewer.Workspace;
        Assert.Equal(["table1", "table2"], viewer.ClickableTables.Order());

        // The first table does not exist.
        viewer.Click("table99");
        viewer.Click("table2");
        Assert.Equal(("diagram 3", "table2"), Assert.Single(viewer.Shown));
        Assert.Same(viewer, workspace.Diagram.Viewer);
        Assert.Equal("diagram 3", workspace.Diagram.Current!.Text);
        Assert.Equal(0, viewer.DisposeCount);
        Assert.Equal(["table1", "table2", "table3"], viewer.ClickableTables.Order());

        // A new option draws the same tables in a new viewer.
        var next = new ExplorableViewerStub();
        Diagrams.Viewer = next;
        workspace.Options.ShowTypes = false;
        Assert.Same(next, workspace.Diagram.Viewer);
        Assert.Equal(1, viewer.DisposeCount);
        Assert.Equal(["table1", "table2", "table3"], next.ClickableTables.Order());

        // The table of the panel folds too, then the panel starts again from it.
        next.Click("table1");
        Assert.Equal(["Table1"], GetVisible(workspace));
        workspace.Selection.Show(workspace.Selection.Tables.MatchingTables[0]);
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
        Structures.Saved = SampleStructures.CreateChain();
        Structure.SetResult(Structures.Saved);
        await workspace.AnalyzeAsync();

        Assert.Same(next, workspace.Diagram.Viewer);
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
        workspace.Selection.Show(workspace.Selection.Tables.MatchingTables[2]);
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

        workspace.Selection.Perspectives.Start();
        Assert.Empty(viewer.SelectedTables!);
        viewer.Drag("table3");
        viewer.Drag("unknown");
        Assert.Equal(["Table3"], dragged);
        workspace.Selection.Perspectives.Add(workspace.Selection.Tables.MatchingTables[2]);
        workspace.Selection.Perspectives.Add(workspace.Selection.Tables.MatchingTables[4]);
        workspace.Selection.Perspectives.Add(workspace.Selection.Tables.MatchingTables[4]);
        Assert.Equal(["table3", "table5"], viewer.SelectedTables);
        Assert.Equal(["table3", "table5"], viewer.Shown.Select(item => item.TableId));

        // The click still explores, and the outlines remain.
        viewer.Click("table2");
        Assert.Equal(["table3", "table5"], viewer.SelectedTables);

        var next = new ExplorableViewerStub();
        Diagrams.Viewer = next;
        workspace.Selection.Perspectives.Name = "Billing";
        await workspace.Selection.Perspectives.SaveAsync();

        Assert.Equal("Table3 Table5", Contents.Explored[^1]);
        Assert.Same(next, workspace.Diagram.Viewer);
        Assert.Null(next.SelectedTables);
        Assert.Equal(["table3", "table5"], next.ClickableTables.Order());
        Assert.Equal(("Sales - Billing", false), (workspace.Diagram.Name, workspace.Selection.IsEntireDatabase));
        Assert.True(workspace.Selection.Perspectives.Items[0].IsSelected);
        Assert.DoesNotContain(workspace.Selection.Tables.MatchingTables, table => table.IsSelected);
        next.Click("table3");
        Assert.Single(next.Shown);

        workspace.Selection.Show(workspace.Selection.Tables.MatchingTables[0]);
        Assert.False(workspace.Selection.Perspectives.Items[0].IsSelected);
        Assert.Equal("Sales - Table1", workspace.Diagram.Name);
        workspace.Selection.Perspectives.Open(workspace.Selection.Perspectives.Items[0]);
        Assert.Equal("Sales - Billing", workspace.Diagram.Name);
        Assert.Empty(Errors);
    }

    [Fact]
    public async Task EditedTablesAreAlwaysInTheDiagram()
    {
        var viewer = await OpenOrdersAsync();
        using var workspace = viewer.Workspace;
        var tables = workspace.Selection.Tables.MatchingTables;
        workspace.Selection.Perspectives.Start();
        Assert.Empty(viewer.Shown);

        // Table2 is already there, so nothing moves. Table5 is not.
        workspace.Selection.Perspectives.Add(tables[1]);
        Assert.Empty(viewer.Shown);
        workspace.Selection.Perspectives.Add(tables[4]);
        Assert.Equal("table5", Assert.Single(viewer.Shown).TableId);
        Assert.Equal(["Table1", "Table2", "Table5"], GetVisible(workspace));
        Assert.Equal("Sales - Table1", workspace.Diagram.Name);

        // Another table of the panel and the options keep the list.
        workspace.Selection.Show(tables[3]);
        Assert.Equal(["Table2", "Table3", "Table4", "Table5"], GetVisible(workspace));
        workspace.Options.ShowTypes = false;
        Assert.Equal(["Table2", "Table3", "Table4", "Table5"], GetVisible(workspace));

        // Table5 is still a neighbor of Table4. Table2 leaves.
        workspace.Selection.Perspectives.Remove(workspace.Selection.Perspectives.Tables[1]);
        Assert.Contains("Table5", GetVisible(workspace));
        workspace.Selection.Perspectives.Remove(workspace.Selection.Perspectives.Tables[0]);
        Assert.Equal(["Table3", "Table4", "Table5"], GetVisible(workspace));

        // What was explored stays after a cancellation.
        workspace.Selection.Perspectives.Add(tables[0]);
        workspace.Selection.Perspectives.Cancel();
        Assert.Equal(["Table3", "Table4", "Table5"], GetVisible(workspace));
        Assert.Empty(Errors);
    }

    [Fact]
    public async Task ModifiedPerspectiveIsDrawnLiveThenRestored()
    {
        Perspectives.Saved.Add(Factory.CreatePerspective(1, "Billing", [("dbo", "Table1"), ("dbo", "Table3"), ("dbo", "Gone")]));
        var viewer = await OpenOrdersAsync();
        using var workspace = viewer.Workspace;
        var billing = workspace.Selection.Perspectives.Items[0];
        workspace.Selection.Perspectives.Open(billing);
        var count = Diagrams.Requested.Count;
        workspace.Selection.Perspectives.Edit(billing);
        Assert.Equal(count, Diagrams.Requested.Count);
        Assert.Equal(("Sales - Billing", "0 tables, 1 missing"), (workspace.Diagram.Name, workspace.Diagram.TableCount));

        workspace.Selection.Perspectives.Add(workspace.Selection.Tables.MatchingTables[4]);
        workspace.Selection.Perspectives.Remove(workspace.Selection.Perspectives.Tables[0]);
        Assert.Equal(["Table3", "Table5"], GetVisible(workspace));
        Assert.Equal(("Sales - Billing", "0 tables, 1 missing"), (workspace.Diagram.Name, workspace.Diagram.TableCount));

        // The same tables after an analysis, then an empty list, which does not open the entire database.
        Structures.Saved = SampleStructures.CreateChain();
        await AnalyzeAgainAsync(workspace);
        Assert.Equal(["Table3", "Table5"], GetVisible(workspace));
        while (workspace.Selection.Perspectives.Tables.Count > 0)
            workspace.Selection.Perspectives.Remove(workspace.Selection.Perspectives.Tables[0]);
        Assert.Equal((false, null), (workspace.Selection.IsEntireDatabase, workspace.Diagram.Current));
        workspace.Selection.Perspectives.Add(workspace.Selection.Tables.MatchingTables[1]);
        Assert.Equal(["Table2"], GetVisible(workspace));
        Assert.Equal("Sales", workspace.Diagram.Name);

        workspace.Selection.Perspectives.Cancel();
        Assert.Equal(["Table1", "Table3"], GetVisible(workspace));
        Assert.Equal(("Sales - Billing", true), (workspace.Diagram.Name, billing.IsSelected));
        Assert.Empty(Errors);
    }

    [Fact]
    public async Task PerspectiveOfALargeDatabaseStartsFromAnEmptyPage()
    {
        Defaults.IsLarge = true;
        Structures.Saved = SampleStructures.CreateChain();
        using var workspace = await OpenAsync(1, true);
        workspace.Selection.Perspectives.Start();
        Assert.Null(workspace.Diagram.Current);
        workspace.Selection.Perspectives.Add(workspace.Selection.Tables.MatchingTables[2]);
        Assert.Equal(["Table3"], GetVisible(workspace));
        Assert.NotNull(workspace.Diagram.Current);
        workspace.Selection.Perspectives.Cancel();
        Assert.Equal((null, false), (workspace.Diagram.Current, workspace.Selection.HasSelection));
        Assert.Empty(Errors);
    }

    [Fact]
    public async Task EntireDatabaseDoesNotMoveDuringACreation()
    {
        Structures.Saved = SampleStructures.CreateChain();
        using var workspace = await OpenAsync(1, true);
        var count = Diagrams.Requested.Count;
        workspace.Selection.Perspectives.Start();
        workspace.Selection.Perspectives.Add(workspace.Selection.Tables.MatchingTables[2]);
        workspace.Selection.Perspectives.Cancel();
        Assert.Equal((count, true), (Diagrams.Requested.Count, workspace.Selection.IsEntireDatabase));
    }

    private IList<string> GetVisible(WorkspaceViewModel workspace)
    {
        Assert.NotNull(workspace.Diagram.Current);
        return Contents.Visible;
    }

    [Fact]
    public async Task PerspectiveFollowsTheTablesOfEachAnalysis()
    {
        Perspectives.Saved.Add(Factory.CreatePerspective(1, "Billing", [("dbo", "Orders"), ("dbo", "Lines")]));
        Structures.Saved = SampleStructures.CreateStructure("Orders", "Customers", "Lines");
        using var workspace = await OpenAsync(1, true);
        workspace.Selection.Perspectives.Open(workspace.Selection.Perspectives.Items[0]);
        Assert.Equal("Orders Lines", Contents.Explored[^1]);
        Assert.DoesNotContain("missing", workspace.Diagram.TableCount);

        foreach (var (tables, explored, count) in new[] { ("Orders", "Orders", "0 tables, 1 missing"), ("Lines Orders", "Orders Lines", "0 tables") })
        {
            Structures.Saved = SampleStructures.CreateStructure(tables.Split(' '));
            await AnalyzeAgainAsync(workspace);
            Assert.Equal(explored, Contents.Explored[^1]);
            Assert.Equal(count, workspace.Diagram.TableCount);
        }

        Assert.Empty(Errors);
        Structures.Saved = SampleStructures.CreateStructure("Customers");
        await AnalyzeAgainAsync(workspace);
        Assert.True(workspace.Selection.IsEntireDatabase);
        Assert.Equal(["No table of the perspective \"Billing\" exists any more. The entire database is shown."], Errors);

        workspace.Selection.Perspectives.Open(workspace.Selection.Perspectives.Items[0]);
        Assert.Equal("No table of the perspective \"Billing\" exists in this database.", Errors[^1]);
        Assert.True(workspace.Selection.IsEntireDatabase);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeletedPerspectiveLeavesTheScreen(bool isLarge)
    {
        Perspectives.Saved.Add(Factory.CreatePerspective(1, "Billing", [("dbo", "Orders")]));
        Perspectives.Saved.Add(Factory.CreatePerspective(2, "Stock", [("dbo", "Lines")]));
        Structures.Saved = SampleStructures.CreateStructure("Orders", "Lines");
        Defaults.IsLarge = isLarge;
        using var workspace = await OpenAsync(1, true);
        workspace.Selection.Perspectives.Open(workspace.Selection.Perspectives.Items[0]);

        // Another perspective leaves the display alone.
        await workspace.Selection.Perspectives.DeleteAsync(workspace.Selection.Perspectives.Items[1]);
        Assert.Equal("Sales - Billing", workspace.Diagram.Name);

        await workspace.Selection.Perspectives.DeleteAsync(workspace.Selection.Perspectives.Items[0]);
        Assert.Equal((!isLarge, !isLarge, "Sales"), (workspace.Selection.IsEntireDatabase, workspace.Diagram.Current is not null, workspace.Diagram.Name));
        Assert.Equal(isLarge, workspace.Message.StartsWith("2 tables. Choose a table"));
        Assert.Empty(Errors);
    }

    private async Task AnalyzeAgainAsync(WorkspaceViewModel workspace)
    {
        Structure = new TaskCompletionSource<IDatabaseStructure>();
        Structure.SetResult(Structures.Saved);
        await workspace.AnalyzeAsync();
    }

    // Table1 is referenced by Table2, then Table2 by Table3, and so on. Table1 is shown with Table2.
    private async Task<ExplorableViewerStub> OpenOrdersAsync()
    {
        Structures.Saved = SampleStructures.CreateChain();
        var workspace = await OpenAsync(1, true);
        var viewer = new ExplorableViewerStub { Workspace = workspace };
        Diagrams.Viewer = viewer;
        workspace.Selection.Show(workspace.Selection.Tables.MatchingTables[0]);
        return viewer;
    }

    private static string GetUsers(WorkspaceViewModel workspace) => string.Join(", ", workspace.Selection.Tables.TableUsers!.Rows
        .Select(row => row is TableUserViewModel user ? user.Description : $"[{row}]"));

    [Fact]
    public async Task UsedFieldsNeedAViewAProcedureOrAFunction()
    {
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        using var workspace = await OpenAsync(1, true);
        var used = workspace.Options.AvailableColumnDisplays.Single(item => item.Display == ColumnDisplayEnum.KeysAndUsedColumns);
        workspace.Options.ColumnDisplay = used;
        Assert.Equal((false, ColumnDisplayEnum.All), (used.IsAvailable, workspace.Options.ColumnDisplay.Display));

        // An analysis of an older version did not search the fields.
        var totals = workspace.Selection.Views.Items.Single(item => item.Name == "Totals");
        workspace.Selection.ShowTables(totals);
        workspace.Options.ColumnDisplay = used;
        Assert.Equal((true, used, ColumnDisplayEnum.KeysAndUsedColumns), (used.IsAvailable, workspace.Options.ColumnDisplay, Contents.RequestedColumns[^1]));
        Assert.Contains("Select Analyze", workspace.Diagram.FieldsNotice);

        // Without source, only the keys stay. The choice comes back with the next source.
        workspace.Selection.Show(workspace.Selection.Tables.MatchingTables[0]);
        Assert.Equal((ColumnDisplayEnum.Keys, false, ""), (workspace.Options.ColumnDisplay.Display, used.IsAvailable, workspace.Diagram.FieldsNotice));
        workspace.Selection.ShowTables(totals);
        Assert.Equal((used, true), (workspace.Options.ColumnDisplay, used.IsSelected));

        // The new analysis knows the fields of one table.
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        var (tables, views) = (Structures.Saved.Schemas[0].Tables, Structures.Saved.Schemas[0].Views);
        views[0].Dependencies!.UsedColumns.Add(tables[0], []);
        views[1].Dependencies!.UsedColumns.Add(tables[3], null);
        Structure.SetResult(Structures.Saved);
        await workspace.AnalyzeAsync();
        Assert.Equal("1 table shows all its fields, because the used ones are not all known.", workspace.Diagram.FieldsNotice);
        views[1].Dependencies!.UsedColumns[tables[3]] = [];
        Assert.Equal((used, ""), (workspace.Options.ColumnDisplay, workspace.Diagram.FieldsNotice));
        Assert.Empty(Errors);
    }

    [Fact]
    public async Task UsersOfATableTakeThePlaceOfTheTables()
    {
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        using var workspace = await OpenAsync(1, true);
        Assert.Equal([2, 2, 1, 3, 1], workspace.Selection.Tables.MatchingTables.Take(5).Select(table => table.UserCount));
        Assert.Equal(("Used by 3 objects", "Used by 1 object"), (workspace.Selection.Tables.MatchingTables[3].UsersText, workspace.Selection.Tables.MatchingTables[4].UsersText));
        Assert.Equal("The tables used by 1 object are not known, so some uses may be missing.", workspace.Selection.Tables.UsersNotice);

        workspace.Selection.Tables.Search = "table4";
        var explored = Contents.Explored.Count;
        workspace.Selection.Tables.ShowUsers(Assert.Single(workspace.Selection.Tables.MatchingTables));
        Assert.Equal("Used by Table4", workspace.Selection.Tables.TableUsers!.Title);
        Assert.Equal("[Views], Names, Totals, through Names, [Procedures], Import, through Totals", GetUsers(workspace));
        Assert.Equal((explored, true), (Contents.Explored.Count, workspace.Selection.IsEntireDatabase));

        // The list stays when one of its objects is shown, and follows the next analysis.
        var totals = workspace.Selection.Tables.TableUsers.Rows.OfType<TableUserViewModel>().First(user => user.Item.Name == "Totals").Item;
        workspace.Selection.ShowTables(totals);
        Assert.Equal(("Table1 Table4", true), (Contents.Explored[^1], totals.IsSelected));
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        Structures.Saved.Schemas[0].StoredProcedures.RemoveAt(0);
        Structure.SetResult(Structures.Saved);
        await workspace.AnalyzeAsync();
        Assert.Equal("[Views], Names, Totals, through Names", GetUsers(workspace));
        Assert.True(workspace.Selection.Tables.TableUsers!.Rows.OfType<TableUserViewModel>().Last().Item.IsSelected);

        workspace.Selection.Tables.HideUsers();
        Assert.Equal((true, "table4", 1), (workspace.Selection.Tables.TableUsers is null, workspace.Selection.Tables.Search, workspace.Selection.Tables.MatchingTables.Count));

        // Nothing uses the table any more.
        workspace.Selection.Tables.ShowUsers(workspace.Selection.Tables.MatchingTables[0]);
        Structures.Saved = SampleStructures.CreateChain();
        await workspace.AnalyzeAsync();
        Assert.Equal((true, null, 0), (workspace.Selection.Tables.TableUsers is null, workspace.Selection.Tables.UsersNotice, workspace.Selection.Tables.MatchingTables[0].UserCount));
    }

    [Fact]
    public async Task SqlTextFollowsTheDiagram()
    {
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        Structures.Saved.Schemas[0].Views[0].Definition = "CREATE VIEW Totals";
        using var workspace = await OpenAsync(1, true);
        Assert.Equal((null, true, false), (workspace.Diagram.SqlSource?.Name, workspace.Panels.Tables.IsShown, workspace.Panels.Sql.IsShown));

        var totals = workspace.Selection.Views.Items[^1];
        workspace.Selection.ShowTables(totals);
        Assert.Equal(("SQL of the view Totals", "CREATE VIEW Totals", null), (workspace.Diagram.SqlSource!.SqlTitle, workspace.Diagram.SqlSource.SqlText, workspace.Diagram.SqlSource.SqlNotice));
        Assert.True(workspace.Panels.Sql.IsShown);
        workspace.Selection.ShowTables(workspace.Selection.Views.Items[1]);
        Assert.Equal(("", "The SQL text of this view cannot be read."), (workspace.Diagram.SqlSource.SqlText, workspace.Diagram.SqlSource.SqlNotice));

        // The choice of the user is kept for the next object.
        workspace.Panels.Toggle(workspace.Panels.Sql);
        workspace.Selection.Show(workspace.Selection.Tables.MatchingTables[0]);
        Assert.Null(workspace.Diagram.SqlSource);
        Assert.False(workspace.Panels.Sql.IsAvailable);
        workspace.Selection.ShowTables(totals);
        Assert.Equal((true, false), (workspace.Panels.Sql.IsAvailable, workspace.Panels.Sql.IsShown));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ObjectWithoutTableShowsOnlyItsSqlText(bool isLarge)
    {
        Defaults.IsLarge = isLarge;
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        Structures.Saved.Schemas[0].Views[2].Definition = "SELECT 1";
        using var workspace = await OpenAsync(1, true);
        var constant = workspace.Selection.Views.Items[0];
        workspace.Selection.ShowTables(constant);
        Assert.Equal((constant, true, "SELECT 1"), (workspace.Diagram.SqlSource, constant.IsSelected, workspace.Diagram.SqlSource!.SqlText));
        Assert.Equal((null, false, false, false), (workspace.Diagram.Current, workspace.Diagram.CanSave, workspace.Selection.HasSelection, workspace.Selection.IsEntireDatabase));
        Assert.Equal("This view uses no table of this database.", workspace.Message);
        workspace.Options.ShowTypes = false;
        Assert.Null(workspace.Diagram.Current);

        // The next analysis keeps the object, then finds its tables.
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        Structure.SetResult(Structures.Saved);
        await workspace.AnalyzeAsync();
        Assert.Equal(("Constant", null, false), (workspace.Diagram.SqlSource?.Name, workspace.Diagram.Current, workspace.Selection.IsEntireDatabase));
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        Structures.Saved.Schemas[0].Views[2].Dependencies!.Tables.Add(Structures.Saved.Schemas[0].Tables[1]);
        await workspace.AnalyzeAsync();
        Assert.Equal(("Constant", "Table2"), (workspace.Diagram.SqlSource?.Name, Contents.Explored[^1]));
        Assert.Empty(Errors);

        // The object disappears.
        workspace.Selection.ShowTables(workspace.Selection.Views.Items[2]);
        Assert.Equal("Old", workspace.Diagram.SqlSource!.Name);
        Structures.Saved = SampleStructures.CreateChain();
        await workspace.AnalyzeAsync();
        Assert.Equal((null, !isLarge), (workspace.Diagram.SqlSource?.Name, workspace.Selection.IsEntireDatabase));
        Assert.StartsWith("The view \"Old\" no longer exists", Assert.Single(Errors));
    }

    [Fact]
    public async Task EditedPerspectiveStaysVisibleBesideAnObjectWithoutTable()
    {
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        using var workspace = await OpenAsync(1, true);
        workspace.Selection.Perspectives.Start();
        workspace.Selection.ShowTables(workspace.Selection.Views.Items[0]);
        Assert.Null(workspace.Diagram.Current);
        workspace.Selection.Perspectives.Toggle(workspace.Selection.Tables.MatchingTables[0]);
        Assert.Equal(["Table1"], GetVisible(workspace));
        Assert.Equal("Constant", workspace.Diagram.SqlSource?.Name);
        workspace.Selection.ShowTables(workspace.Selection.Views.Items[2]);
        Assert.Equal(["Table1"], GetVisible(workspace));
        Assert.Equal("Old", workspace.Diagram.SqlSource?.Name);
    }

    [Fact]
    public async Task ViewShowsItsTablesThenTheUserExplores()
    {
        var viewer = new ExplorableViewerStub();
        Diagrams.Viewer = viewer;
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        using var workspace = await OpenAsync(1, true);
        var views = workspace.Selection.Views;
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
        workspace.Selection.ShowTables(totals);
        Assert.Equal(["Table1", "Table4"], GetVisible(workspace));
        Assert.Equal(("Table1 Table4", true), (Contents.Explored[^1], totals.IsSelected));
        Assert.Equal(("Sales - Totals", true, false), (workspace.Diagram.Name, workspace.Selection.HasSelection, workspace.Selection.IsEntireDatabase));

        viewer.Click("table1");
        Assert.Equal(["Table1", "Table2", "Table4"], GetVisible(workspace));
        workspace.Options.ShowTypes = false;
        Assert.Equal(["Table1", "Table2", "Table4"], GetVisible(workspace));
        workspace.Selection.Show(workspace.Selection.Tables.MatchingTables[4]);
        Assert.False(totals.IsSelected);

        // A view without known table replaces the diagram with its SQL text.
        views.Search = "";
        Assert.Equal("Sales - Table5", workspace.Diagram.Name);
        workspace.Selection.ShowTables(views.MatchingItems[2]);
        Assert.Equal((null, "Old"), (workspace.Diagram.Current, workspace.Diagram.SqlSource?.Name));
        views.Search = "unknown";
        Assert.True(views.HasNoMatch);
        Assert.Empty(Errors);
    }

    [Fact]
    public async Task UnreadableViewGivesItsReasonInsteadOfAnotherAnalysis()
    {
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        var views = Structures.Saved.Schemas[0].Views;
        views[3].DependenciesError = "no such table: Gone";
        using var workspace = await OpenAsync(1, true);
        Assert.Equal("The tables used by some views cannot be read. Point to a view to see the reason.", workspace.Selection.Views.Notice);
        Assert.Equal("The tables used by this view cannot be read. no such table: Gone", workspace.Selection.Views.MatchingItems[2].Notice);

        views[3].DependenciesError = null;
        views[3].Dependencies = Factory.CreateDependencies([], [], [], []);
        await AnalyzeAgainAsync(workspace);
        Assert.Null(workspace.Selection.Views.Notice);
    }

    [Fact]
    public async Task ChosenViewFollowsTheAnalysis()
    {
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        using var workspace = await OpenAsync(1, true);
        workspace.Selection.ShowTables(workspace.Selection.Views.MatchingItems[3]);

        // The same view now uses another table.
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        var schema = Structures.Saved.Schemas[0];
        schema.Views[0].Dependencies!.Tables.Add(schema.Tables[4]);
        await AnalyzeAgainAsync(workspace);
        Assert.Equal(["Table1", "Table4", "Table5"], GetVisible(workspace));
        Assert.Equal((true, "Sales - Totals"), (workspace.Selection.Views.MatchingItems[3].IsSelected, workspace.Diagram.Name));
        Assert.Empty(Errors);

        Structures.Saved = SampleStructures.CreateChain();
        await AnalyzeAgainAsync(workspace);
        Assert.Equal((false, true), (workspace.Selection.Views.HasItems, workspace.Selection.IsEntireDatabase));
        Assert.Equal(["The view \"Totals\" no longer exists, or its tables are not known. The entire database is shown."], Errors);
    }

    [Fact]
    public async Task ProcedureBehavesLikeAView()
    {
        Diagrams.Viewer = new ExplorableViewerStub();
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        using var workspace = await OpenAsync(1, true);
        var procedures = workspace.Selection.StoredProcedures;
        Assert.Equal((true, null), (procedures.HasItems, procedures.Notice));
        Assert.Equal(("Search procedures", "No procedures match your search."), (procedures.SearchLabel, procedures.NoMatchText));
        Assert.Equal(["Import", "Purge", "Refresh"], procedures.MatchingItems.Select(item => item.Name));
        Assert.Equal((false, "No table of this database was found for this procedure."),
            (procedures.MatchingItems[1].HasTables, procedures.MatchingItems[1].Notice));

        workspace.Selection.ShowTables(procedures.MatchingItems[0]);
        Assert.Equal(["Table1", "Table2", "Table4", "Table5"], GetVisible(workspace));
        Assert.Equal((true, "Sales - Import"), (procedures.MatchingItems[0].IsSelected, workspace.Diagram.Name));

        workspace.Selection.Perspectives.Start();
        workspace.Selection.Perspectives.Toggle(procedures.MatchingItems[0]);
        Assert.Equal((true, true, 4), (procedures.MatchingItems[0].IsAdded, procedures.MatchingItems[2].IsAdded, workspace.Selection.Perspectives.Tables.Count));
        workspace.Selection.Perspectives.Cancel();

        // A view with the same name is another object.
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        Structures.Saved.Schemas[0].Views[2].Name = "Import";
        Structures.Saved.Schemas[0].StoredProcedures[1].Dependencies = null;
        await AnalyzeAgainAsync(workspace);
        Assert.Equal("The tables used by some procedures are not known. Select Analyze to read them.", procedures.Notice);
        Assert.Equal(["The procedure \"Import\" no longer exists, or its tables are not known. The entire database is shown."], Errors);

        Structures.Saved = SampleStructures.CreateChain();
        await AnalyzeAgainAsync(workspace);
        Assert.False(procedures.HasItems);
    }

    [Fact]
    public async Task FunctionBehavesLikeAView()
    {
        Diagrams.Viewer = new ExplorableViewerStub();
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        using var workspace = await OpenAsync(1, true);
        var functions = workspace.Selection.Functions;
        Assert.Equal((true, null), (functions.HasItems, functions.Notice));
        Assert.Equal(("Search functions", "No functions match your search."), (functions.SearchLabel, functions.NoMatchText));
        Assert.Equal(["GetTotal", "Twice"], functions.MatchingItems.Select(item => item.Name));
        Assert.Equal((false, "No table of this database was found for this function."),
            (functions.MatchingItems[1].HasTables, functions.MatchingItems[1].Notice));

        workspace.Selection.ShowTables(functions.MatchingItems[0]);
        Assert.Equal(["Table3"], GetVisible(workspace));
        Assert.Equal((true, "Sales - GetTotal"), (functions.MatchingItems[0].IsSelected, workspace.Diagram.Name));

        workspace.Selection.Perspectives.Start();
        workspace.Selection.Perspectives.Toggle(functions.MatchingItems[0]);
        Assert.Equal((true, 1), (functions.MatchingItems[0].IsAdded, workspace.Selection.Perspectives.Tables.Count));
        workspace.Selection.Perspectives.Cancel();

        // A procedure with the same name is another object.
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        Structures.Saved.Schemas[0].StoredProcedures[1].Name = "GetTotal";
        await AnalyzeAgainAsync(workspace);
        Assert.Equal(["Table3"], GetVisible(workspace));
        Assert.True(functions.MatchingItems[0].IsSelected);

        Structures.Saved = SampleStructures.CreateChain();
        await AnalyzeAgainAsync(workspace);
        Assert.Equal(["The function \"GetTotal\" no longer exists, or its tables are not known. The entire database is shown."], Errors);
        Assert.False(functions.HasItems);
    }

    [Fact]
    public async Task ViewAddsAllItsTablesToThePerspective()
    {
        var viewer = new ExplorableViewerStub();
        Diagrams.Viewer = viewer;
        Defaults.IsLarge = true;
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        using var workspace = await OpenAsync(1, true);
        var (constant, names, old, totals) = (workspace.Selection.Views.MatchingItems[0], workspace.Selection.Views.MatchingItems[1],
            workspace.Selection.Views.MatchingItems[2], workspace.Selection.Views.MatchingItems[3]);
        Assert.False(totals.CanAdd);
        workspace.Selection.Perspectives.Start();
        Assert.Equal((false, true, false, true), (constant.CanAdd, names.CanAdd, old.CanAdd, totals.CanAdd));

        // Table4 is already added, so only Table1 is new.
        workspace.Selection.Perspectives.Toggle(names);
        Assert.Equal((true, false, false, true), (names.IsAdded, names.CanAdd, totals.IsAdded, totals.CanAdd));
        workspace.Selection.Perspectives.Toggle(totals);
        Assert.Equal((true, false), (totals.IsAdded, totals.CanAdd));
        Assert.Equal(["Table4", "Table1"], workspace.Selection.Perspectives.Tables.Select(table => table.TableName));
        Assert.Equal(["Table1", "Table4"], GetVisible(workspace));

        // The tables of the perspective stay while another view is shown.
        workspace.Selection.Perspectives.Remove(workspace.Selection.Perspectives.Tables[0]);
        Assert.Equal((false, true), (totals.IsAdded, totals.CanAdd));
        workspace.Selection.ShowTables(names);
        Assert.Equal(["Table1", "Table4"], GetVisible(workspace));
        Assert.Equal(["table1"], viewer.SelectedTables);

        // The check mark removes the tables of the view.
        workspace.Selection.Perspectives.Toggle(totals);
        workspace.Selection.Perspectives.Toggle(totals);
        Assert.Empty(workspace.Selection.Perspectives.Tables);
        workspace.Selection.Perspectives.Cancel();
        Assert.Equal((false, false), (totals.CanAdd, totals.IsAdded));
        Assert.Equal("Sales - Names", workspace.Diagram.Name);
        Assert.Empty(Errors);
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

    private DisplayModelRepositoryStub Models { get; set; } = new();

    [Fact]
    public async Task LookOfTheDiagramsReturnsAtTheNextOpening()
    {
        var sales = Models.Add(1, "Sales");
        Structures.Saved = SampleStructures.CreateStructure("Orders", "Customers");
        using (var workspace = await OpenAsync(1, true))
        {
            Assert.Empty(Models.Settings);
            workspace.Options.Layout = DiagramLayoutEnum.Vertical;
            workspace.Options.ShowTypes = false;
            workspace.Options.ColumnDisplay = workspace.Options.AvailableColumnDisplays[1];

            // A choice that cannot be drawn is not kept.
            Diagrams.Error = "Too large.";
            workspace.Options.Layout = DiagramLayoutEnum.Horizontal;
            Diagrams.Error = null;
        }

        using var reopened = await OpenAsync(1, true);
        Assert.Equal((DiagramLayoutEnum.Vertical, false, ColumnDisplayEnum.Keys), (reopened.Options.Layout, reopened.Options.ShowTypes, reopened.Options.ColumnDisplay.Display));
        Assert.Equal((DiagramLayoutEnum.Vertical, false), (Diagrams.RequestedOptions[^1].Layout, Diagrams.RequestedOptions[^1].ShowTypes));
        Assert.Single(Models.Settings);
    }

    [Fact]
    public async Task OtherDisplaySettingsReplaceThePerspectivesAndTheLook()
    {
        var sales = Models.Add(1, "Sales");
        Models.Add(2, "Archives");
        Models.Settings[2] = Factory.CreateDisplaySettings(DiagramLayoutEnum.Vertical, false, [], ColumnDisplayEnum.None);
        Structures.Saved = SampleStructures.CreateStructure("Orders", "Customers");
        Perspectives.Saved.Add(Factory.CreatePerspective(1, "Billing", [("dbo", "Orders")]));
        using var workspace = await OpenAsync(1, true);
        workspace.Selection.Perspectives.Edit(workspace.Selection.Perspectives.Items[0]);

        Perspectives.Saved.Clear();
        Perspectives.Saved.Add(Factory.CreatePerspective(2, "Stock", [("dbo", "Customers")]));
        await Models.UseAsync(sales, Models.Models[1]);
        await workspace.RenewDisplayAsync();

        Assert.Equal((false, "Stock"), (workspace.Selection.Perspectives.IsEditing, Assert.Single(workspace.Selection.Perspectives.Items).Name));
        Assert.Equal((true, DiagramLayoutEnum.Vertical, false, ColumnDisplayEnum.None),
            (workspace.Selection.IsEntireDatabase, workspace.Options.Layout, workspace.Options.ShowTypes, workspace.Options.ColumnDisplay.Display));
        Assert.Contains("It will also disappear from \"Archives\".", (await workspace.Selection.Perspectives.GetDeleteQuestionAsync(workspace.Selection.Perspectives.Items[0])).Question);
        Assert.Empty(Errors);
    }

    [Fact]
    public async Task UnreadableStructureIsExplained()
    {
        Structures.LoadingError = "The database is locked.";
        using var workspace = CreateWorkspace(1, true);
        Assert.Equal("The database is locked.", await workspace.OpenAsync());
        Assert.False(workspace.Selection.HasStructure);
        Assert.Empty(Diagrams.Requested);
    }

    private static string GetNames(WorkspaceViewModel workspace) => string.Join(' ', workspace.Selection.Tables.MatchingTables.Select(item => item.Name));

    private IDatabase CreateDatabase(int id) =>
        Factory.CreateDatabase(id, "Sales", null, null, null);

    private WorkspaceViewModel CreateWorkspace(int id, bool isAnalyzed) => new WorkspaceSetup
    {
        Status = Status,
        Structures = Structures,
        Diagrams = Diagrams,
        Contents = Contents,
        Defaults = Defaults,
        Perspectives = Perspectives,
        Favorites = Favorites,
        Models = Models
    }.Create(CreateDatabase(id), isAnalyzed, Analysis);

    private async Task<WorkspaceViewModel> OpenAsync(int id, bool isAnalyzed)
    {
        var workspace = CreateWorkspace(id, isAnalyzed);
        workspace.DiagramFailed += Errors.Add;
        Assert.Null(await workspace.OpenAsync());
        return workspace;
    }
}
