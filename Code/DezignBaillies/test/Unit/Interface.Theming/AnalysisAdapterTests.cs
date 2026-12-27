using DezignBaillies.Adapters;
using DezignBaillies.Application;
using DezignBaillies.Contracts.Databases;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class AnalysisAdapterTests
{
    [Theory]
    [InlineData(0, "0 tables")]
    [InlineData(1, "1 table")]
    [InlineData(2, "2 tables")]
    public async Task ProgressAndResultAreShown(int count, string text)
    {
        var (error, statuses) = await AnalyzeAsync(() => Task.FromResult(count));
        Assert.Null(error);
        Assert.Equal(["Analyzing database \"Sales\"...", $"Database \"Sales\" analyzed: {text}."], statuses);
    }

    [Fact]
    public async Task FailureReturnsItsReason()
    {
        var (error, statuses) = await AnalyzeAsync(() => throw new InvalidOperationException("Unreadable."));
        Assert.Equal("Unreadable.", error);
        Assert.Equal("Analysis of database \"Sales\" failed.", statuses[^1]);
    }

    [Fact]
    public async Task StoppedAnalysisIsNotAFailure()
    {
        var (error, statuses) = await AnalyzeAsync(() => throw new OperationCanceledException());
        Assert.Null(error);
        Assert.Single(statuses);
    }

    private static async Task<(string? Error, IList<string> Statuses)> AnalyzeAsync(Func<Task<int>> analysis)
    {
        var factory = new EntityFactory();
        var database = factory.CreateDatabase(1, "Sales", null, null, factory.CreateDatabaseStructure([]));
        var statuses = new List<string>();
        using var adapter = new AnalysisAdapter(new StructuresStub { Analysis = analysis });
        adapter.StatusChanged += statuses.Add;
        return (await adapter.AnalyzeAsync(database), statuses);
    }

    internal class StructuresStub : IDatabaseStructureService
    {
        public required Func<Task<int>> Analysis { get; set; }

        public Task<int> AnalyzeAsync(IDatabase database, Action started, CancellationToken cancellationToken)
        {
            started();
            return Analysis();
        }
    }
}
