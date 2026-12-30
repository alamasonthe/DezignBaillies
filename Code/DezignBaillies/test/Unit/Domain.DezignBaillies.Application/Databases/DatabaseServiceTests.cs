using DezignBaillies.Application;
using DezignBaillies.Application.Databases;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;
using DezignBaillies.Contracts.Structure;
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
        Assert.Equal(Now, database.LastOpenedAt);
    }

    [Fact]
    public async Task EditedDatabaseCanKeepItsNameButNotTakeAnotherOne()
    {
        var database = await AddAsync(1, "Sales");
        await AddAsync(2, "Stock");
        var naming = await CreateService().GetNamingAsync(database);
        Assert.Equal(("Sales", null), (naming.CurrentName, naming.GetError("SALES")));

        var settings = new ConnectionSettings { ContributionId = "sqlite", ConnectionSettingsJson = "new" };
        Assert.Equal("The name 'stock' is already used.", await CreateService().UpdateAsync(database, "stock", settings));
        Assert.Equal(("Sales", Settings), (database.Name, database.ConnectionSettings));

        Assert.Null(await CreateService().UpdateAsync(database, " sales ", settings));
        Assert.Equal(("sales", settings), (database.Name, database.ConnectionSettings));

        Repository.IsDuplicate = true;
        Assert.Contains("another instance", await CreateService().UpdateAsync(database, "Other", settings));
        Assert.Equal("sales", database.Name);
    }

    [Fact]
    public async Task OpeningIsDatedAndRemovedDatabaseIsForgotten()
    {
        var database = await AddAsync(1, "Sales");
        database.LastOpenedAt = null;
        await CreateService().SaveOpeningAsync(database);
        Assert.Equal((Now, Now), (database.LastOpenedAt, Repository.OpenedAt));

        await CreateService().RemoveAsync(database);
        Assert.Empty(Repository.Databases);
    }

    private async Task<IDatabase> AddAsync(int id, string name)
    {
        var (database, _) = await CreateService().AddAsync(name, Settings);
        database!.Id = id;
        return database;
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

    private DatabaseService CreateService() => new(Repository, new EntityFactory(), new FixedTime());

    private class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static DateTimeOffset Now => new(2026, 12, 29, 14, 0, 0, TimeSpan.Zero);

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

        public DateTimeOffset? OpenedAt { get; set; }

        public Task<bool> UpdateAsync(IDatabase database, string name, IConnectionSettings connectionSettings) => Task.FromResult(!IsDuplicate);

        public Task DeleteAsync(IDatabase database)
        {
            Databases.Remove(database);
            return Task.CompletedTask;
        }

        public Task SaveOpeningAsync(IDatabase database, DateTimeOffset openedAt)
        {
            OpenedAt = openedAt;
            return Task.CompletedTask;
        }

        public Task<IDictionary<int, int>> GetTableCountsAsync() => throw new NotSupportedException();
        public Task<IDatabaseStructure?> GetStructureAsync(int databaseId) => throw new NotSupportedException();
        public Task SaveStructureAsync(IDatabase database, IDatabaseStructure structure, DateTimeOffset analyzedAt, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
