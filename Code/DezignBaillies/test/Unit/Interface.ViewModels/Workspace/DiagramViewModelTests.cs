using DezignBaillies.Application.Diagrams;
using DezignBaillies.Contracts.Diagrams;
using TestSupport;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public sealed class DiagramViewModelTests : WorkspaceTestBase
{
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
        workspace.Diagram.SqlSource.TextsError = "Select Analyze.";
        Assert.Equal("The SQL text of this view cannot be read. Select Analyze.", workspace.Diagram.SqlSource.SqlNotice);

        // The choice of the user is kept for the next object.
        workspace.Panels.Toggle(workspace.Panels.Sql);
        workspace.Selection.Show(workspace.Selection.Tables.MatchingTables[0]);
        Assert.Null(workspace.Diagram.SqlSource);
        Assert.Equal((true, false), (workspace.Panels.Sql.IsAvailable, workspace.Panels.Sql.IsShown));
        workspace.Selection.ShowTables(totals);
        Assert.Equal((true, false), (workspace.Panels.Sql.IsAvailable, workspace.Panels.Sql.IsShown));
    }
}
