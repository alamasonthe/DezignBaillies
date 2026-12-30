using DezignBaillies.Services;
using DezignBaillies.Application;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Structure;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class AnalysisServiceTests
{
    [Theory]
    [InlineData(0, 0, 0, 0, "0 tables")]
    [InlineData(1, 0, 0, 0, "1 table")]
    [InlineData(2, 1, 0, 0, "2 tables, 1 view")]
    [InlineData(2, 0, 1, 0, "2 tables, 1 stored procedure")]
    [InlineData(2, 0, 0, 1, "2 tables, 1 function")]
    [InlineData(1, 2, 3, 4, "1 table, 2 views, 3 stored procedures, 4 functions")]
    public async Task ProgressAndResultAreShown(int tables, int views, int storedProcedures, int functions, string text)
    {
        var (error, statuses) = await AnalyzeAsync(() => Task.FromResult(CreateStructure(tables, views, storedProcedures, functions)));
        Assert.Null(error);
        Assert.Equal(["Analyzing database \"Sales\"...", $"Database \"Sales\" analyzed: {text}."], statuses);
    }

    [Theory]
    [InlineData(1, 0, "1 table, 1 view, 1 index")]
    [InlineData(1, 1, "1 table, 1 view, 2 indexes, 1 trigger")]
    public async Task IndexesAndTriggersOfTablesAndViewsAreCounted(int ofTable, int ofView, string text)
    {
        var factory = new EntityFactory();
        var structure = CreateStructure(1, 1, 0, 0);
        for (var index = 0; index < ofTable; index++)
            structure.Schemas[0].Tables[0].Indexes.Add(factory.CreateIndex($"I{index}", false, []));
        for (var index = 0; index < ofView; index++)
        {
            structure.Schemas[0].Views[0].Indexes.Add(factory.CreateIndex($"I{index}", false, []));
            structure.Schemas[0].Views[0].Triggers.Add(factory.CreateTrigger($"R{index}", null, [], null));
        }

        var (_, statuses) = await AnalyzeAsync(() => Task.FromResult(structure));
        Assert.Equal($"Database \"Sales\" analyzed: {text}.", statuses[^1]);
    }

    [Fact]
    public async Task FailureReturnsItsReason()
    {
        var (error, statuses) = await AnalyzeAsync(() => throw new InvalidOperationException("Unreadable."));
        Assert.Equal("Unreadable.", error);
        Assert.Equal("Analysis of database \"Sales\" failed.", statuses[^1]);
    }

    [Fact]
    public async Task ClosingTheApplicationIsNotAFailure()
    {
        var structures = new StructuresStub { Analysis = () => throw new OperationCanceledException() };
        var service = new AnalysisService(structures, new StatusService());
        structures.Started = service.Dispose;
        service.Completed += (_, _) => Assert.Fail("A stopped analysis has no result.");

        await service.AnalyzeAsync(CreateDatabase());
    }

    [Fact]
    public async Task OperationCancelledByTheModuleIsAFailure()
    {
        var (error, _) = await AnalyzeAsync(() => throw new OperationCanceledException("Sign-in cancelled."));
        Assert.Equal("Sign-in cancelled.", error);
    }

    private static IDatabaseStructure CreateStructure(int tables, int views, int storedProcedures, int functions)
    {
        var factory = new EntityFactory();
        return factory.CreateDatabaseStructure([factory.CreateSchema(null, "main",
            [.. Enumerable.Range(0, tables).Select(index => factory.CreateTable("main", $"T{index}", [], null, []))],
            [.. Enumerable.Range(0, views).Select(index => factory.CreateView("main", $"V{index}", [], null))],
            [.. Enumerable.Range(0, storedProcedures).Select(index => factory.CreateStoredProcedure("main", $"P{index}", [], null))],
            [.. Enumerable.Range(0, functions).Select(index => factory.CreateFunction("main", $"F{index}", null))])]);
    }

    private static async Task<(string? Error, IList<string> Statuses)> AnalyzeAsync(Func<Task<IDatabaseStructure>> analysis)
    {
        var statuses = new List<string>();
        var status = new StatusService();
        using var service = new AnalysisService(new StructuresStub { Analysis = analysis }, status);
        status.Changed += statuses.Add;
        var results = new List<string?>();
        service.Completed += (_, error) => results.Add(error);
        await service.AnalyzeAsync(CreateDatabase());
        return (Assert.Single(results), statuses);
    }

    private static IDatabase CreateDatabase()
    {
        var factory = new EntityFactory();
        return factory.CreateDatabase(1, "Sales", null, null, null, factory.CreateDatabaseStructure([]));
    }

    internal class StructuresStub : IDatabaseStructureService
    {
        public required Func<Task<IDatabaseStructure>> Analysis { get; set; }
        public Action? Started { get; set; }
        public int CallCount { get; set; }

        public Task<IDatabaseStructure> AnalyzeAsync(IDatabase database, Action started, CancellationToken cancellationToken)
        {
            CallCount++;
            started();
            Started?.Invoke();
            return Analysis();
        }
    }
}
