using DezignBaillies.ViewModels.Workspace;
using TestSupport;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class ObjectContentViewModelTests : WorkspaceTestBase
{
    private async Task<WorkspaceViewModel> OpenChainAsync()
    {
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        return await OpenAsync(1, true);
    }

    [Fact]
    public async Task TableShowsItsScriptWithoutReadingItsData()
    {
        using var workspace = await OpenChainAsync();
        workspace.Selection.Show(workspace.Selection.Tables.Items[0]);

        Assert.True(workspace.Panels.Sql.IsShown);
        Assert.Equal(("Table1", "SQL of the table Table1", "CREATE TABLE Table1", null), (workspace.Content.Name, workspace.Content.SqlTitle, workspace.Content.SqlText, workspace.Content.SqlNotice));
        Assert.Empty(Executions.Readings);

        // The entire database is no object.
        workspace.Selection.Show(null);
        Assert.Equal((false, ""), (workspace.Panels.Sql.IsAvailable, workspace.Content.SqlText));
    }

    [Fact]
    public async Task DataAreReadOnlyWhenTheirTabIsVisible()
    {
        using var workspace = await OpenChainAsync();
        var (content, tables) = (workspace.Content, workspace.Selection.Tables.Items);
        workspace.Selection.Show(tables[0]);
        content.SelectedTab = 1;
        Assert.Equal(("Table1", true, "Reading the data..."), (Executions.Names, content.FirstRows.IsReading, content.FirstRows.Message));
        Executions.Answer(["Id", "Name"], ["1", null], ["2", ""]);
        Assert.Equal(("Id Name", 2, null, "", "2 rows."), (string.Join(' ', content.FirstRows.ColumnNames), content.FirstRows.Rows.Count, content.FirstRows.Rows[0][1], content.FirstRows.Rows[1][1], content.FirstRows.Message));

        // Another look at the same rows reads nothing.
        content.SelectedTab = 0;
        content.SelectedTab = 1;
        workspace.Panels.Toggle(workspace.Panels.Sql);
        workspace.Panels.Toggle(workspace.Panels.Sql);
        Assert.Single(Executions.Readings);

        // A hidden panel waits.
        workspace.Panels.Toggle(workspace.Panels.Sql);
        workspace.Selection.Show(tables[1]);
        Assert.Equal((1, 0), (Executions.Readings.Count, content.FirstRows.Rows.Count));
        workspace.Panels.Toggle(workspace.Panels.Sql);
        Assert.Equal("Table1 Table2", Executions.Names);

        // A procedure has no data, but the tab comes back with the next table or view.
        workspace.Selection.ShowTables(workspace.Selection.StoredProcedures.Items[0]);
        Assert.Equal((false, 0, true), (content.HasData, content.SelectedTab, Executions.Readings[1].Token.IsCancellationRequested));
        workspace.Selection.ShowTables(workspace.Selection.Views.Items[^1]);
        Assert.Equal(("Table1 Table2 Totals", 1), (Executions.Names, content.SelectedTab));
    }

    [Fact]
    public async Task OnlyTheLastQueryCounts()
    {
        using var workspace = await OpenChainAsync();
        var rows = workspace.Content.FirstRows;
        workspace.Content.SelectedTab = 1;
        workspace.Selection.Show(workspace.Selection.Tables.Items[0]);
        workspace.Selection.Show(workspace.Selection.Tables.Items[1]);
        Assert.Equal((true, false, "Reading the data..."), (Executions.Readings[0].Token.IsCancellationRequested, Executions.Readings[1].Token.IsCancellationRequested, rows.Message));
        Executions.Answer(["Id"], ["1"], ["2"], ["3"]);
        Assert.Equal("First 3 rows. There may be more.", rows.Message);

        // The user cancels, then nothing is read before they ask for it.
        _ = rows.RefreshAsync();
        Assert.Equal((0, false), (rows.Rows.Count, rows.CanRefresh));
        rows.Cancel();
        Assert.Equal((3, "The reading was canceled.", true), (Executions.Readings.Count, rows.Message, rows.CanRefresh));
        _ = rows.RefreshAsync();
        Executions.Readings[^1].Answer.SetResult((null, "The server cannot be reached."));
        Assert.Equal(("The server cannot be reached.", true, 0), (rows.Message, rows.CanRefresh, rows.Rows.Count));

        _ = rows.RefreshAsync();
        workspace.Dispose();
        Assert.True(Executions.Readings[^1].Token.IsCancellationRequested);
    }

    [Fact]
    public async Task MenuShowsTheDataOfATableOrOfAView()
    {
        using var workspace = await OpenChainAsync();
        var (tables, views) = (workspace.Selection.Tables.Items, workspace.Selection.Views.Items);
        workspace.Panels.Toggle(workspace.Panels.Sql);
        workspace.Selection.Show(tables[0]);

        // Only the asked table is read, and not the previous one.
        workspace.ShowData(tables[2]);
        Assert.Equal(("Table3", "Table3", true, 1), (workspace.Diagram.Item?.Name, Executions.Names, workspace.Panels.Sql.IsShown, workspace.Content.SelectedTab));

        workspace.Content.SelectedTab = 0;
        workspace.ShowData(views.First(view => view.Name == "Constant"));
        Assert.Equal(("Table3 Constant", 1), (Executions.Names, workspace.Content.SelectedTab));

        // It is already on the screen.
        workspace.Content.SelectedTab = 0;
        workspace.ShowData(workspace.Content.Item as AddableItemViewModel ?? tables[0]);
        Assert.Equal(("Table3 Constant", 1), (Executions.Names, workspace.Content.SelectedTab));
    }

    [Fact]
    public async Task NewAnalysisReadsTheDataAgain()
    {
        using var workspace = await OpenChainAsync();
        workspace.ShowData(workspace.Selection.Tables.Items[0]);
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        await AnalyzeAgainAsync(workspace);
        Assert.Equal(("Table1 Table1", 1), (Executions.Names, workspace.Content.SelectedTab));
    }

    [Fact]
    public async Task EnlargedPanelGivesTheDiagramItsPlaceBack()
    {
        using var workspace = await OpenChainAsync();
        var panel = workspace.Panels.Sql;
        workspace.Selection.Show(workspace.Selection.Tables.Items[0]);
        workspace.Panels.ToggleSize();
        Assert.Equal((true, "Show the diagram again"), (panel.IsEnlarged, panel.EnlargeText));
        workspace.Selection.Show(workspace.Selection.Tables.Items[1]);
        Assert.True(panel.IsEnlarged);
        workspace.Panels.Toggle(panel);
        Assert.False(panel.IsEnlarged);
        workspace.Panels.Toggle(panel);
        workspace.Panels.ToggleSize();
        workspace.Selection.Show(null);
        Assert.False(panel.IsEnlarged);
    }
}
