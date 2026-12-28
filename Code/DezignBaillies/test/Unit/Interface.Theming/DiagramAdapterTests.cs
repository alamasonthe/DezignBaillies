using System.IO;
using DezignBaillies.Adapters;
using DezignBaillies.Application;
using DezignBaillies.Application.Databases;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DiagramAdapterTests
{
    [Fact]
    public async Task ViewerIsReturnedAndProgressIsShown()
    {
        var diagrams = new DiagramsStub();
        var (viewer, error, statuses) = await OpenAsync(diagrams);
        Assert.Same(diagrams.Viewer, viewer);
        Assert.Null(error);
        Assert.Equal(["Generating diagram for \"Sales\"...", "Diagram for \"Sales\" generated."], statuses);
    }

    [Fact]
    public async Task FailureReturnsItsReason()
    {
        var (viewer, error, statuses) = await OpenAsync(new DiagramsStub { Error = "No viewer." });
        Assert.Null(viewer);
        Assert.Equal("No viewer.", error);
        Assert.Equal("Diagram for \"Sales\" failed.", statuses[^1]);
    }

    [Fact]
    public async Task TextIsSavedUnchangedAndTheFileNameIsShown()
    {
        var storage = new StorageStub();
        var (error, statuses) = await SaveAsync(storage);
        Assert.Null(error);
        Assert.Equal(("C:\\Diagrams\\Sales.mmd", "text\n"), storage.Saved);
        Assert.Equal(["Diagram saved to \"Sales.mmd\"."], statuses);
    }

    [Fact]
    public async Task FailedWritingReturnsItsReason()
    {
        var (error, statuses) = await SaveAsync(new StorageStub { Error = new IOException("The disk is full.") });
        Assert.Equal("The disk is full.", error);
        Assert.Empty(statuses);

        (error, _) = await SaveAsync(new StorageStub { Error = new UnauthorizedAccessException("Access to 'Sales.tmp' is denied.") });
        Assert.Equal("Access to this file or folder is denied.", error);
    }

    private static async Task<(string? Error, IList<string> Statuses)> SaveAsync(StorageStub storage)
    {
        var statuses = new List<string>();
        var adapter = new DiagramAdapter(new ExplorationStub(), new DiagramsStub(), storage);
        adapter.StatusChanged += statuses.Add;
        return (await adapter.SaveAsync(new DatabaseDiagram { Text = "text\n" }, "C:\\Diagrams\\Sales.mmd"), statuses);
    }

    private static async Task<(object? Viewer, string? Error, IList<string> Statuses)> OpenAsync(DiagramsStub diagrams)
    {
        var statuses = new List<string>();
        var adapter = new DiagramAdapter(new ExplorationStub(), diagrams, new StorageStub());
        adapter.StatusChanged += statuses.Add;
        var (diagram, error) = await adapter.OpenAsync("Sales", new DatabaseStructure(), new DiagramOptions());
        return (diagram?.Viewer, error, statuses);
    }

    internal class StorageStub : IDiagramStorage
    {
        public (string Path, string Diagram)? Saved { get; set; }
        public Exception? Error { get; set; }

        public Task SaveAsync(string path, string diagram)
        {
            Saved = (path, diagram);
            return Error is null ? Task.CompletedTask : Task.FromException(Error);
        }
    }

    internal class ExplorationStub : IDatabaseExplorationService
    {
        public IDatabaseStructure Structure { get; set; } = new DatabaseStructure();
        public IDatabaseStructure Neighborhood { get; set; } = new DatabaseStructure();
        public IList<(string Table, int Levels)> Explored { get; set; } = [];
        public IList<int> AvailableLevels { get; set; } = [1, 2, 3];
        public int DefaultLevels { get; set; } = 2;
        public bool IsLarge { get; set; }
        public string? Error { get; set; }

        public Task<bool> IsLargeAsync(IDatabaseStructure structure) => Task.FromResult(IsLarge);

        public Task<int> GetDefaultLevelsAsync() => Task.FromResult(DefaultLevels);

        public Task<IDatabaseStructure> LoadStructureAsync(IDatabase database) =>
            Error is null ? Task.FromResult(Structure) : throw new InvalidOperationException(Error);

        public IDatabaseStructure GetNeighborhood(IDatabaseStructure structure, ITable table, int levels)
        {
            Explored.Add((table.Name, levels));
            return Neighborhood;
        }
    }

    internal class DiagramsStub : IDatabaseDiagramService
    {
        public IDiagramOptions DefaultOptions { get; set; } = new DiagramOptions();
        public IList<IDiagramOptions> RequestedOptions { get; set; } = [];
        public IList<IDatabaseStructure> Requested { get; set; } = [];
        public object Viewer { get; set; } = new();
        public string? Error { get; set; }
        public Func<Task<IDatabaseDiagram>>? Opening { get; set; }

        public Task<IDiagramOptions> GetDefaultOptionsAsync() => Task.FromResult(DefaultOptions);

        public IDiagramOptions CreateOptions(DiagramLayoutEnum layout, bool showTypes) =>
            new DiagramOptions { Layout = layout, ShowTypes = showTypes };

        Task<IDatabaseDiagram> IDatabaseDiagramService.OpenAsync(IDatabaseStructure structure, IDiagramOptions options)
        {
            RequestedOptions.Add(options);
            Requested.Add(structure);
            if (Opening is not null)
                return Opening();

            return Error is null ? Task.FromResult<IDatabaseDiagram>(new DatabaseDiagram { Viewer = Viewer }) : throw new InvalidOperationException(Error);
        }
    }
}
