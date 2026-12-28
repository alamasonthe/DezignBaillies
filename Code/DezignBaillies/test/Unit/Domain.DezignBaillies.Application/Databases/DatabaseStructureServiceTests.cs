using DezignBaillies.Application;
using DezignBaillies.Application.Databases;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures.DatabaseAnalysis;
using DezignBaillies.Contracts.Persistence;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public sealed class DatabaseStructureServiceTests : IDisposable
{
    private AnalysisStub Analysis { get; set; } = new();
    private RepositoryStub Repository { get; set; } = new();
    private IList<string> Started { get; set; } = [];
    private DatabaseStructureService Service { get; set; }

    public DatabaseStructureServiceTests()
    {
        Service = new DatabaseStructureService(Analysis, Repository);
    }

    public void Dispose() => Analysis.Release.Dispose();

    [Fact]
    public async Task SavedStructureIsReturned()
    {
        Analysis.Release.Set();
        var structure = await AnalyzeAsync("Sales");
        Assert.Same(structure, Repository.Saved["Sales"]);
    }

    [Fact]
    public async Task BlockingModuleDoesNotBlockTheCallerAndAnalysesFollowEachOther()
    {
        // The stub blocks its thread, so a call on this thread would never return.
        var first = AnalyzeAsync("First");
        var second = AnalyzeAsync("Second");
        Assert.False(first.IsCompleted);
        Assert.Equal(["First"], Started);

        Analysis.Release.Set();
        await Task.WhenAll(first, second);

        Assert.Equal(["First", "Second"], Started);
        Assert.Equal(["First", "Second"], Repository.Saved.Keys);
        Assert.Equal(1, Analysis.MaximumSimultaneousCalls);
    }

    [Fact]
    public async Task FailureIsReportedAndTheNextAnalysisStillRuns()
    {
        Analysis.FailingSettings = "First";
        var first = AnalyzeAsync("First");
        var second = AnalyzeAsync("Second");
        Analysis.Release.Set();

        Assert.Equal("Unreadable.", (await Assert.ThrowsAsync<InvalidDataException>(() => first)).Message);
        var structure = await second;
        Assert.Same(structure, Repository.Saved["Second"]);
        Assert.Equal(["Second"], Repository.Saved.Keys);
    }

    [Fact]
    public async Task CancellationSavesNothingAndDoesNotStartTheQueue()
    {
        using var closing = new CancellationTokenSource();
        var first = AnalyzeAsync("First", closing.Token);
        var second = AnalyzeAsync("Second", closing.Token);
        await closing.CancelAsync();
        Analysis.Release.Set();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => second);
        Assert.Equal(["First"], Started);
        Assert.Empty(Repository.Saved);
    }

    private Task<IDatabaseStructure> AnalyzeAsync(string name, CancellationToken? cancellationToken = null)
    {
        var factory = new EntityFactory();
        var database = factory.CreateDatabase(1, name, null, factory.CreateConnectionSettings("test", name),
            factory.CreateDatabaseStructure([]));
        return Service.AnalyzeAsync(database, () => Started.Add(name), cancellationToken ?? TestContext.Current.CancellationToken);
    }

    private class AnalysisStub : IDatabaseAnalysisService
    {
        private int _calls;

        public ManualResetEventSlim Release { get; set; } = new();
        public string? FailingSettings { get; set; }
        public int MaximumSimultaneousCalls { get; set; }

        public Task<IDatabaseStructure> ExtractStructureAsync(IConnectionSettings settings)
        {
            MaximumSimultaneousCalls = Math.Max(MaximumSimultaneousCalls, Interlocked.Increment(ref _calls));
            Release.Wait();
            Interlocked.Decrement(ref _calls);
            if (settings.ConnectionSettingsJson == FailingSettings)
                throw new InvalidDataException("Unreadable.");

            var factory = new EntityFactory();
            ITable CreateTable(string name) => factory.CreateTable("main", name, [], null, []);
            return Task.FromResult(factory.CreateDatabaseStructure(
                [factory.CreateSchema(null, "main", [CreateTable("A")], [], []), factory.CreateSchema(null, "other", [CreateTable("B")], [], [])]));
        }

        public IConnectionSettings CreateConnectionSettings(string contributionId) => throw new NotSupportedException();
        public Task<(bool Success, string? ErrorMessage)> TryConnectionAsync(IConnectionSettings settings) => throw new NotSupportedException();
        public IConnectionPage? GetConnectionPage(IConnectionSettings settings, IDatabaseNaming naming) => throw new NotSupportedException();
    }

    private class RepositoryStub : IDatabaseRepository
    {
        public IDictionary<string, IDatabaseStructure> Saved { get; set; } = new Dictionary<string, IDatabaseStructure>();

        public Task SaveStructureAsync(IDatabase database, IDatabaseStructure structure, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Saved.Add(database.Name, structure);
            return Task.CompletedTask;
        }

        public Task<IList<IDatabase>> GetAllAsync() => throw new NotSupportedException();
        public Task<IDictionary<int, int>> GetTableCountsAsync() => throw new NotSupportedException();
        public Task<bool> AddAsync(IDatabase database) => throw new NotSupportedException();
        public Task<IDatabaseStructure?> GetStructureAsync(int databaseId) => throw new NotSupportedException();
    }
}
