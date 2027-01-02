using DezignBaillies.Application.Diagrams;
using DezignBaillies.Contracts.Diagrams;
using TestSupport;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public sealed class WorkspaceViewModelTests : WorkspaceTestBase
{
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
        Structure.SetResult(Factory.CreateDatabaseStructure([], [], [], []));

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
        Structure.SetResult(Factory.CreateDatabaseStructure([], [], [], []));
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
        Structure.SetResult(Factory.CreateDatabaseStructure([], [], [], []));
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
        Structure.SetResult(Factory.CreateDatabaseStructure([], [], [], []));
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
}
