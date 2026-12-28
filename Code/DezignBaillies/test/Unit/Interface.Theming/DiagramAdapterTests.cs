using DezignBaillies.Adapters;
using DezignBaillies.Application;
using DezignBaillies.Contracts.Databases;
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

    private static async Task<(object? Viewer, string? Error, IList<string> Statuses)> OpenAsync(DiagramsStub diagrams)
    {
        var factory = new EntityFactory();
        var statuses = new List<string>();
        var adapter = new DiagramAdapter(diagrams);
        adapter.StatusChanged += statuses.Add;
        var database = factory.CreateDatabase(1, "Sales", null, null, null, factory.CreateDatabaseStructure([]));
        var (viewer, error) = await adapter.OpenAsync(database);
        return (viewer, error, statuses);
    }

    internal class DiagramsStub : IDatabaseDiagramService
    {
        public IList<string> Requested { get; set; } = [];
        public object Viewer { get; set; } = new();
        public string? Error { get; set; }
        public Func<Task<object>>? Opening { get; set; }

        Task<object> IDatabaseDiagramService.OpenAsync(IDatabase database)
        {
            Requested.Add(database.Name);
            if (Opening is not null)
                return Opening();

            return Error is null ? Task.FromResult(Viewer) : throw new InvalidOperationException(Error);
        }
    }
}
