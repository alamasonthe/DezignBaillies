using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.ViewModels.Workspace;
using TestSupport;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public sealed class DiagramSelectionViewModelTests : WorkspaceTestBase
{
    [Fact]
    public async Task OneKindIsOpenAndASearchOpensAllOfThem()
    {
        var storage = Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        storage.Schemas[0].Functions.Clear();
        using var workspace = await OpenAsync(1, true);
        var objects = workspace.Selection.Objects;
        string Write() => string.Join(", ", objects.Rows.Select(row => $"{row.Name}{(row.Level == 0 ? $" ({row.CountText})" : "")}"));

        // A kind without object has no heading.
        Assert.Equal("Tables (5), Table1, Table2, Table3, Table4, Table5, Views (4), Procedures (3)", Write());
        objects.Expand(objects.Rows[6], true);
        Assert.Equal("Tables (5), Views (4), Constant, Names, Old, Totals, Procedures (3)", Write());
        Assert.Equal(("Constant", 2, 1), (objects.SelectedRow?.Name, objects.HeadingsAbove.Count, objects.HeadingsBelow.Count));
        Assert.StartsWith("The tables used by some views", objects.Notice);

        workspace.Selection.Perspectives.Start();
        workspace.Selection.Perspectives.Name = "Totals of the year";
        workspace.Selection.Perspectives.Add(workspace.Selection.Tables.Items[0]);
        await workspace.Selection.Perspectives.SaveAsync();
        objects.Search = "t al";
        Assert.Equal("Tables (0 of 5), Views (1 of 4), Totals, Procedures (0 of 3)", Write());
        Assert.Equal((1, null), (Assert.Single(workspace.Selection.Perspectives.MatchingItems).TableCount, objects.Notice));
        objects.Search = "year";
        Assert.Equal((false, 1), (objects.HasNoMatch, workspace.Selection.Perspectives.MatchingItems.Count));
        objects.Search = "import";
        Assert.Equal((0, "No perspectives match your search."), (workspace.Selection.Perspectives.MatchingItems.Count, workspace.Selection.Perspectives.ListMessage));
        Assert.Equal("Tables (0 of 5), Views (0 of 4), Procedures (1 of 3), Import", Write());

        // The same kind is open again, even after an analysis.
        objects.Search = "";
        await AnalyzeAgainAsync(workspace);
        Assert.Equal("Tables (5), Views (4), Constant, Names, Old, Totals, Procedures (3)", Write());
        Structures.Saved = SampleStructures.CreateStructure("Orders");
        await AnalyzeAgainAsync(workspace);
        Assert.Equal("Tables (1), Orders", Write());
    }

    [Fact]
    public async Task TablesAreSortedAndSearched()
    {
        Structures.Saved = SampleStructures.CreateStructure("orders", "Customers", "Countries");
        using var workspace = await OpenAsync(1, true);
        Assert.Equal("Countries Customers orders", GetNames(workspace));

        workspace.Selection.Objects.Search = " ORD ";
        Assert.Equal("orders", Assert.Single(workspace.Selection.Objects.Rows, row => row.Item is not null).Name);
        Assert.False(workspace.Selection.Objects.HasNoMatch);
        workspace.Selection.Objects.Search = "unknown";
        Assert.True(workspace.Selection.Objects.HasNoMatch);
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

        var orders = workspace.Selection.Tables.Items[1];
        workspace.Selection.Show(orders);
        Assert.True(orders.IsSelected);
        Assert.False(workspace.Selection.IsEntireDatabase);
        Assert.Equal("Sales - Orders", workspace.Diagram.Name);

        workspace.Selection.Show(null);
        Assert.False(orders.IsSelected);
        Assert.Equal("Sales", workspace.Diagram.Name);
        Assert.Equal([Structures.Saved, Contents.Neighborhood, Structures.Saved], Diagrams.Requested);
    }

    [Theory]
    [InlineData("Orders", "Sales - Orders")]
    [InlineData("Products", "Sales", "Table \"Orders\" no longer exists. The entire database is shown.")]
    public async Task AnalysisKeepsTheSelectedTableWhileItExists(string table, string diagramName, params string[] messages)
    {
        Structures.Saved = SampleStructures.CreateStructure("Orders", "Customers");
        using var workspace = await OpenAsync(1, true);
        workspace.Selection.Show(workspace.Selection.Tables.Items[1]);

        Structures.Saved = SampleStructures.CreateStructure(table);
        Structure.SetResult(Structures.Saved);
        await workspace.AnalyzeAsync();

        Assert.Equal(table, GetNames(workspace));
        Assert.Equal(diagramName, workspace.Diagram.Name);
        Assert.Equal(messages, Errors);
        Assert.Equal(diagramName != "Sales", workspace.Selection.Tables.Items[0].IsSelected);
    }

    [Fact]
    public async Task MissingTableOfALargeDatabaseDoesNotOpenTheEntireDatabase()
    {
        Defaults.IsLarge = true;
        Structures.Saved = SampleStructures.CreateStructure("Orders", "Customers");
        using var workspace = await OpenAsync(1, true);
        workspace.Selection.Show(workspace.Selection.Tables.Items[1]);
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
    public async Task ClickIsIgnoredWhileAnotherTableIsBeingDrawn()
    {
        var viewer = await OpenOrdersAsync();
        using var workspace = viewer.Workspace;
        Diagrams.Opening = () => new TaskCompletionSource<IDatabaseDiagram>().Task;
        workspace.Selection.Show(workspace.Selection.Tables.Items[2]);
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
        workspace.Selection.Perspectives.Add(workspace.Selection.Tables.Items[2]);
        workspace.Selection.Perspectives.Add(workspace.Selection.Tables.Items[4]);
        workspace.Selection.Perspectives.Add(workspace.Selection.Tables.Items[4]);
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
        Assert.DoesNotContain(workspace.Selection.Tables.Items, table => table.IsSelected);
        next.Click("table3");
        Assert.Single(next.Shown);

        workspace.Selection.Show(workspace.Selection.Tables.Items[0]);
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
        var tables = workspace.Selection.Tables.Items;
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

        workspace.Selection.Perspectives.Add(workspace.Selection.Tables.Items[4]);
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
        workspace.Selection.Perspectives.Add(workspace.Selection.Tables.Items[1]);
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
        workspace.Selection.Perspectives.Add(workspace.Selection.Tables.Items[2]);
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
        workspace.Selection.Perspectives.Add(workspace.Selection.Tables.Items[2]);
        workspace.Selection.Perspectives.Cancel();
        Assert.Equal((count, true), (Diagrams.Requested.Count, workspace.Selection.IsEntireDatabase));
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

    [Fact]
    public async Task UsersOfATableTakeThePlaceOfTheTables()
    {
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        using var workspace = await OpenAsync(1, true);
        Assert.Equal([2, 2, 1, 3, 1], workspace.Selection.Tables.Items.Take(5).Select(table => table.UserCount));
        Assert.Equal(("Used by 3 objects", "Used by 1 object"), (workspace.Selection.Tables.Items[3].UsersText, workspace.Selection.Tables.Items[4].UsersText));
        Assert.Equal("The tables used by 1 object are not known, so some uses may be missing.", workspace.Selection.Tables.UsersNotice);

        var explored = Contents.Explored.Count;
        workspace.Selection.Tables.ShowUsers(workspace.Selection.Tables.Items[3]);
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
        Assert.Null(workspace.Selection.Tables.TableUsers);

        // Nothing uses the table any more.
        workspace.Selection.Tables.ShowUsers(workspace.Selection.Tables.Items[3]);
        Structures.Saved = SampleStructures.CreateChain();
        await workspace.AnalyzeAsync();
        Assert.Equal((true, null, 0), (workspace.Selection.Tables.TableUsers is null, workspace.Selection.Tables.UsersNotice, workspace.Selection.Tables.Items[0].UserCount));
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
        workspace.Selection.Perspectives.Toggle(workspace.Selection.Tables.Items[0]);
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
        Assert.Equal("Constant Names Old Totals", string.Join(' ', views.Items.Select(item => item.Name)));
        Assert.Equal([false, true, false, true], views.Items.Select(item => item.HasTables));
        Assert.Equal(["This view uses no table of this database.", null, "The tables used by this view are not known. Select Analyze to read them.", null],
            views.Items.Select(item => item.Notice));
        var totals = views.Items[3];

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
        workspace.Selection.Show(workspace.Selection.Tables.Items[4]);
        Assert.False(totals.IsSelected);

        // A view without known table replaces the diagram with its SQL text.
        Assert.Equal("Sales - Table5", workspace.Diagram.Name);
        workspace.Selection.ShowTables(views.Items[2]);
        Assert.Equal((null, "Old"), (workspace.Diagram.Current, workspace.Diagram.SqlSource?.Name));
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
        Assert.Equal("The tables used by this view cannot be read. no such table: Gone", workspace.Selection.Views.Items[2].Notice);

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
        workspace.Selection.ShowTables(workspace.Selection.Views.Items[3]);

        // The same view now uses another table.
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        var schema = Structures.Saved.Schemas[0];
        schema.Views[0].Dependencies!.Tables.Add(schema.Tables[4]);
        await AnalyzeAgainAsync(workspace);
        Assert.Equal(["Table1", "Table4", "Table5"], GetVisible(workspace));
        Assert.Equal((true, "Sales - Totals"), (workspace.Selection.Views.Items[3].IsSelected, workspace.Diagram.Name));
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
        Assert.Equal(["Import", "Purge", "Refresh"], procedures.Items.Select(item => item.Name));
        Assert.Equal((false, "No table of this database was found for this procedure."),
            (procedures.Items[1].HasTables, procedures.Items[1].Notice));

        workspace.Selection.ShowTables(procedures.Items[0]);
        Assert.Equal(["Table1", "Table2", "Table4", "Table5"], GetVisible(workspace));
        Assert.Equal((true, "Sales - Import"), (procedures.Items[0].IsSelected, workspace.Diagram.Name));

        workspace.Selection.Perspectives.Start();
        workspace.Selection.Perspectives.Toggle(procedures.Items[0]);
        Assert.Equal((true, true, 4), (procedures.Items[0].IsAdded, procedures.Items[2].IsAdded, workspace.Selection.Perspectives.Tables.Count));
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
        Assert.Equal(["GetTotal", "Twice"], functions.Items.Select(item => item.Name));
        Assert.Equal((false, "No table of this database was found for this function."),
            (functions.Items[1].HasTables, functions.Items[1].Notice));

        workspace.Selection.ShowTables(functions.Items[0]);
        Assert.Equal(["Table3"], GetVisible(workspace));
        Assert.Equal((true, "Sales - GetTotal"), (functions.Items[0].IsSelected, workspace.Diagram.Name));

        workspace.Selection.Perspectives.Start();
        workspace.Selection.Perspectives.Toggle(functions.Items[0]);
        Assert.Equal((true, 1), (functions.Items[0].IsAdded, workspace.Selection.Perspectives.Tables.Count));
        workspace.Selection.Perspectives.Cancel();

        // A procedure with the same name is another object.
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        Structures.Saved.Schemas[0].StoredProcedures[1].Name = "GetTotal";
        await AnalyzeAgainAsync(workspace);
        Assert.Equal(["Table3"], GetVisible(workspace));
        Assert.True(functions.Items[0].IsSelected);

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
        var (constant, names, old, totals) = (workspace.Selection.Views.Items[0], workspace.Selection.Views.Items[1],
            workspace.Selection.Views.Items[2], workspace.Selection.Views.Items[3]);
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
}
