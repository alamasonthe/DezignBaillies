using System.IO;
using DezignBaillies.Adapters;
using DezignBaillies.Application;
using DezignBaillies.Contracts.Databases;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DiagramAdapterTests
{
    [Fact]
    public async Task ProgressAndPathAreShown()
    {
        var (error, statuses) = await GenerateAsync(new DiagramsStub());
        Assert.Null(error);
        Assert.Equal(["Generating diagram for \"Sales\"...", "Diagram saved: Sales.drawio"], statuses);
    }

    [Fact]
    public async Task FailureReturnsItsReason()
    {
        var (error, statuses) = await GenerateAsync(new DiagramsStub { Error = "Disk full." });
        Assert.Equal("Disk full.", error);
        Assert.Equal("Diagram for \"Sales\" failed.", statuses[^1]);
    }

    private static async Task<(string? Error, IList<string> Statuses)> GenerateAsync(DiagramsStub diagrams)
    {
        var factory = new EntityFactory();
        var statuses = new List<string>();
        var adapter = new DiagramAdapter(diagrams);
        adapter.StatusChanged += statuses.Add;
        var database = factory.CreateDatabase(1, "Sales", null, null, factory.CreateDatabaseStructure([]));
        return (await adapter.GenerateAsync(database), statuses);
    }

    internal class DiagramsStub : IDatabaseDiagramService
    {
        public IList<string> Requested { get; set; } = [];
        public string? Error { get; set; }

        public Task<string> GenerateAsync(IDatabase database)
        {
            Requested.Add(database.Name);
            return Error is null ? Task.FromResult($"{database.Name}.drawio") : throw new IOException(Error);
        }
    }
}
