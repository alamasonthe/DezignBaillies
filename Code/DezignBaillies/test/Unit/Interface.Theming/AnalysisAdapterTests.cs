using DezignBaillies.Adapters;
using DezignBaillies.Application;
using DezignBaillies.Contracts.Databases;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class AnalysisAdapterTests
{
    [Theory]
    [InlineData(0, 0, 0, "0 tables")]
    [InlineData(1, 0, 0, "1 table")]
    [InlineData(2, 1, 0, "2 tables, 1 view")]
    [InlineData(2, 0, 1, "2 tables, 1 stored procedure")]
    [InlineData(1, 2, 3, "1 table, 2 views, 3 stored procedures")]
    public async Task ProgressAndResultAreShown(int tables, int views, int storedProcedures, string text)
    {
        var (error, statuses) = await AnalyzeAsync(() => Task.FromResult(CreateStructure(tables, views, storedProcedures)));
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

    private static IDatabaseStructure CreateStructure(int tables, int views, int storedProcedures)
    {
        var factory = new EntityFactory();
        return factory.CreateDatabaseStructure([factory.CreateSchema(null, "main",
            [.. Enumerable.Range(0, tables).Select(index => factory.CreateTable("main", $"T{index}", [], null, []))],
            [.. Enumerable.Range(0, views).Select(index => factory.CreateView("main", $"V{index}", [], null))],
            [.. Enumerable.Range(0, storedProcedures).Select(index => factory.CreateStoredProcedure("main", $"P{index}", [], null))])]);
    }

    private static async Task<(string? Error, IList<string> Statuses)> AnalyzeAsync(Func<Task<IDatabaseStructure>> analysis)
    {
        var factory = new EntityFactory();
        var database = factory.CreateDatabase(1, "Sales", null, null, null, factory.CreateDatabaseStructure([]));
        var statuses = new List<string>();
        using var adapter = new AnalysisAdapter(new StructuresStub { Analysis = analysis });
        adapter.StatusChanged += statuses.Add;
        return (await adapter.AnalyzeAsync(database), statuses);
    }

    internal class StructuresStub : IDatabaseStructureService
    {
        public required Func<Task<IDatabaseStructure>> Analysis { get; set; }

        public Task<IDatabaseStructure> AnalyzeAsync(IDatabase database, Action started, CancellationToken cancellationToken)
        {
            started();
            return Analysis();
        }
    }
}
