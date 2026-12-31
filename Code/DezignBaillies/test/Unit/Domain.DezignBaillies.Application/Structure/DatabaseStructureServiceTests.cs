using DezignBaillies.Application;
using DezignBaillies.Application.Structure;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures;
using DezignBaillies.Contracts.Persistence;
using DezignBaillies.Contracts.Structure;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public sealed class DatabaseStructureServiceTests : IDisposable
{
    private AnalysisStub Analysis { get; set; } = new();
    private StorageStub Storage { get; set; } = new();
    private TestLogger Logger { get; set; } = new();
    private IList<string> Started { get; set; } = [];
    private DatabaseStructureService Service { get; set; }

    public DatabaseStructureServiceTests()
    {
        Service = new DatabaseStructureService(Analysis, Storage, new EntityFactory(), Logger, new FixedTime());
    }

    public void Dispose() => Analysis.Release.Dispose();

    [Fact]
    public async Task SavedStructureIsReturned()
    {
        Analysis.Release.Set();
        var structure = await AnalyzeAsync("Sales");
        Assert.Same(structure, Storage.Saved["Sales"]);

        // This module gives neither the tables of its view and its procedure, nor a reason.
        Assert.Equal("This type of database does not provide them.", Assert.Single(structure.Schemas[0].Views).DependenciesError);
        Assert.Equal("This type of database does not provide them.", Assert.Single(structure.Schemas[0].StoredProcedures).DependenciesError);
        Assert.Equal("This type of database does not provide them.", Assert.Single(structure.Schemas[0].Functions).DependenciesError);
    }

    [Fact]
    public async Task PartsThatTheModuleDoesNotDescribeAreNotRead()
    {
        Analysis.Release.Set();
        Analysis.Readings.Add(StructureKindEnum.Tables, new StructureReading { State = ReadingStateEnum.Complete });
        Analysis.Readings.Add(StructureKindEnum.Triggers, new StructureReading { State = ReadingStateEnum.Partial, Reason = "One is encrypted." });
        var structure = await AnalyzeAsync("Sales");

        Assert.Equal(Enum.GetValues<StructureKindEnum>().Order(), structure.Readings.Keys.Order());
        Assert.Equal((ReadingStateEnum.Complete, null), (structure.Readings[StructureKindEnum.Tables].State, structure.Readings[StructureKindEnum.Tables].Reason));
        Assert.Equal((ReadingStateEnum.NotRead, "This type of database does not provide them."),
            (structure.Readings[StructureKindEnum.Indexes].State, structure.Readings[StructureKindEnum.Indexes].Reason));

        // Only the parts that are not complete are explained.
        Assert.Contains(Logger.Lines, line => line.StartsWith("Information: Details of database 'Sales': indexes 0"));
        Assert.Contains("Information: Triggers of database 'Sales': partly read. One is encrypted.", Logger.Lines);
        Assert.DoesNotContain(Logger.Lines, line => line.StartsWith("Information: Tables "));
    }

    [Fact]
    public async Task DateChangesOnlyAfterASavedAnalysis()
    {
        Analysis.Release.Set();
        var database = CreateDatabase("Sales");
        await Service.AnalyzeAsync(database, () => { }, TestContext.Current.CancellationToken);
        Assert.Equal(FixedTime.Now, database.LastAnalyzedAt);
        Assert.Equal(FixedTime.Now, Storage.AnalyzedAt);

        var previous = FixedTime.Now.AddDays(-1);
        database.LastAnalyzedAt = previous;
        Analysis.FailingSettings = "Sales";
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service.AnalyzeAsync(database, () => { }, TestContext.Current.CancellationToken));
        Assert.Equal(previous, database.LastAnalyzedAt);

        Analysis.FailingSettings = null;
        using var closing = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Service.AnalyzeAsync(database, closing.Cancel, closing.Token));
        Assert.Equal(previous, database.LastAnalyzedAt);
        Assert.Single(Storage.Saved);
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
        Assert.Equal(["First", "Second"], Storage.Saved.Keys);
        Assert.Equal(1, Analysis.MaximumSimultaneousCalls);
    }

    [Fact]
    public async Task FailureIsReportedAndTheNextAnalysisStillRuns()
    {
        Analysis.FailingSettings = "First";
        var first = AnalyzeAsync("First");
        var second = AnalyzeAsync("Second");
        Analysis.Release.Set();

        Assert.Equal("Unreadable.", (await Assert.ThrowsAsync<InvalidOperationException>(() => first)).Message);
        var structure = await second;
        Assert.Same(structure, Storage.Saved["Second"]);
        Assert.Equal(["Second"], Storage.Saved.Keys);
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
        Assert.Empty(Storage.Saved);
    }

    [Fact]
    public async Task SavedStructureIsReadAndItsAbsenceIsExplained()
    {
        var database = CreateDatabase("Sales");
        Storage.Structure = new DatabaseStructure();
        Assert.Same(Storage.Structure, await Service.LoadAsync(database));

        Storage.Structure = null;
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Service.LoadAsync(database));
        Assert.Equal("The database has not been analyzed.", error.Message);
    }

    private static IDatabase CreateDatabase(string name)
    {
        var factory = new EntityFactory();
        return factory.CreateDatabase(1, name, null, factory.CreateConnectionSettings("test", name), null);
    }

    private Task<IDatabaseStructure> AnalyzeAsync(string name, CancellationToken? cancellationToken = null)
    {
        return Service.AnalyzeAsync(CreateDatabase(name), () => Started.Add(name), cancellationToken ?? TestContext.Current.CancellationToken);
    }

    private class FixedTime : TimeProvider
    {
        public static DateTimeOffset Now { get; set; } = new(2026, 12, 28, 10, 42, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private class AnalysisStub : IDatabaseAnalysisService
    {
        private int _calls;

        public ManualResetEventSlim Release { get; set; } = new();
        public string? FailingSettings { get; set; }
        public IDictionary<StructureKindEnum, IStructureReading> Readings { get; set; } = new Dictionary<StructureKindEnum, IStructureReading>();
        public int MaximumSimultaneousCalls { get; set; }

        public Task<IDatabaseStructure> ExtractStructureAsync(IConnectionSettings settings)
        {
            MaximumSimultaneousCalls = Math.Max(MaximumSimultaneousCalls, Interlocked.Increment(ref _calls));
            Release.Wait();
            Interlocked.Decrement(ref _calls);
            if (settings.ConnectionSettingsJson == FailingSettings)
                throw new InvalidOperationException("Unreadable.");

            var factory = new EntityFactory();
            ITable CreateTable(string name) => factory.CreateTable("main", name, [], null, []);
            var structure = factory.CreateDatabaseStructure(
                [factory.CreateSchema(null, "main", [CreateTable("A")], [factory.CreateView("main", "Unread", [], null)],
                    [factory.CreateStoredProcedure("main", "Unread", [], null)], [factory.CreateFunction("main", "Unread", null)]), factory.CreateSchema(null, "other", [CreateTable("B")], [], [], [])]);
            structure.Readings = new Dictionary<StructureKindEnum, IStructureReading>(Readings);
            return Task.FromResult(structure);

        }

        public IConnectionSettings CreateConnectionSettings(string contributionId) => throw new NotSupportedException();
        public Task<(bool Success, string? ErrorMessage)> TryConnectionAsync(IConnectionSettings settings) => throw new NotSupportedException();
        public IConnectionPage? GetConnectionPage(IConnectionSettings settings, IDatabaseNaming naming) => throw new NotSupportedException();
    }

    private class StorageStub : IDatabaseStructureStorage
    {
        public IDictionary<string, IDatabaseStructure> Saved { get; set; } = new Dictionary<string, IDatabaseStructure>();
        public IDatabaseStructure? Structure { get; set; }
        public DateTimeOffset? AnalyzedAt { get; set; }

        public Task SaveAsync(IDatabase database, IDatabaseStructure structure, DateTimeOffset analyzedAt, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AnalyzedAt = analyzedAt;
            Saved.Add(database.Name, structure);
            return Task.CompletedTask;
        }

        public Task<IDictionary<int, int>> GetTableCountsAsync() => throw new NotSupportedException();
        public Task<IDatabaseStructure?> GetAsync(int databaseId) => Task.FromResult(Structure);
    }
}
