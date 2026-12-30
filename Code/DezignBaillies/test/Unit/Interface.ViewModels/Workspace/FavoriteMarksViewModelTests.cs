using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.ViewModels.Workspace;
using TestSupport;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public sealed class FavoriteMarksViewModelTests : WorkspaceTestBase
{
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
}
