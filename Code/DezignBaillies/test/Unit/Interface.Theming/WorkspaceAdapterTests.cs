using DezignBaillies.Adapters;
using DezignBaillies.Application;
using DezignBaillies.Application.Databases;
using DezignBaillies.Contracts.Databases;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public sealed class WorkspaceAdapterTests : IDisposable
{
    private EntityFactory Factory { get; set; } = new();
    private AnalysisAdapterTests.StructuresStub Structures { get; set; }
    private DiagramAdapterTests.DiagramsStub Diagrams { get; set; } = new() { Viewer = new ViewerStub() };
    private TaskCompletionSource<IDatabaseStructure> Structure { get; set; } = new();
    private AnalysisAdapter Analysis { get; set; }
    private IList<string> Errors { get; set; } = [];

    public WorkspaceAdapterTests()
    {
        Structures = new AnalysisAdapterTests.StructuresStub { Analysis = () => Structure.Task };
        Analysis = new AnalysisAdapter(Structures);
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

    private IDatabase CreateDatabase(int id) =>
        Factory.CreateDatabase(id, "Sales", null, null, null, Factory.CreateDatabaseStructure([]));

    private async Task<WorkspaceAdapter> OpenAsync(int id, bool isAnalyzed)
    {
        var workspace = new WorkspaceAdapter(CreateDatabase(id), isAnalyzed, Analysis, new DiagramAdapter(Diagrams, new DiagramAdapterTests.StorageStub()));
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
