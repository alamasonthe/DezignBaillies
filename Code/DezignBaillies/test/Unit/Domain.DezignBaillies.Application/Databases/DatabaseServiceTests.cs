using DezignBaillies.Application;
using DezignBaillies.Application.Databases;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DatabaseServiceTests
{
    private RepositoryStub Repository { get; set; } = new();
    private ConnectionSettings Settings { get; set; } =
        new() { ContributionId = "sqlite", ConnectionSettingsJson = "{}" };

    [Fact]
    public async Task NewDatabaseIsSavedWithItsTrimmedNameAndConnection()
    {
        var (added, error) = await CreateService().AddAsync("  Sales ", Settings);

        Assert.Null(error);
        var database = Assert.Single(await CreateService().GetAllAsync());
        Assert.Same(added, database);
        Assert.Equal("Sales", database.Name);
        Assert.Same(Settings, database.ConnectionSettings);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task EmptyNameIsRefused(string name)
    {
        Assert.Equal((null, "Enter a name."), await CreateService().AddAsync(name, Settings));
        Assert.Empty(Repository.Databases);
    }

    [Theory]
    [InlineData("Été")]
    [InlineData(" éTÉ ")]
    public async Task NameUsedWithAnotherCaseIsRefused(string name)
    {
        await CreateService().AddAsync("été", Settings);

        Assert.Equal((null, $"The name '{name.Trim()}' is already used."), await CreateService().AddAsync(name, Settings));
        Assert.Single(Repository.Databases);
    }

    [Fact]
    public async Task NameSavedInTheMeantimeIsRefused()
    {
        Repository.IsDuplicate = true;
        var (database, error) = await CreateService().AddAsync("Sales", Settings);
        Assert.Null(database);
        Assert.Contains("another instance", error);
    }

    [Fact]
    public async Task NamingUsesTheSavedNames()
    {
        await CreateService().AddAsync("Sales", Settings);
        Assert.Equal("sales-2", (await CreateService().GetNamingAsync()).Propose("sales"));
    }

    private DatabaseService CreateService() => new(Repository, new EntityFactory());

    private class RepositoryStub : IDatabaseRepository
    {
        public IList<IDatabase> Databases { get; set; } = [];
        public bool IsDuplicate { get; set; }

        public Task<IList<IDatabase>> GetAllAsync() => Task.FromResult(Databases);

        public Task<bool> AddAsync(IDatabase database)
        {
            if (!IsDuplicate)
                Databases.Add(database);
            return Task.FromResult(!IsDuplicate);
        }

        public Task<IDictionary<int, int>> GetTableCountsAsync() => throw new NotSupportedException();
        public Task<IDatabaseStructure?> GetStructureAsync(int databaseId) => throw new NotSupportedException();
        public Task SaveStructureAsync(IDatabase database, IDatabaseStructure structure, DateTimeOffset analyzedAt, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
