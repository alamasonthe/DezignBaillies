using Bootstrap;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PersistenceSqlite.EF;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
public sealed class ApplicationStorageTests : IDisposable
{
    private string Folder { get; set; } = Path.Combine(Path.GetTempPath(), $"DezignBaillies_{Guid.NewGuid():N}");
    private TestSettings Settings { get; set; }
    private string DatabasePath => Settings.DatabasePath!;

    public ApplicationStorageTests()
    {
        Settings = new TestSettings { DatabasePath = Path.Combine(Folder, "Data", "application.db") };
    }

    public void Dispose()
    {
        if (Directory.Exists(Folder))
            Directory.Delete(Folder, true);
    }

    [Fact]
    public async Task MissingDatabaseIsCreatedAndItsContentIsKept()
    {
        var json = "{ \"DatabaseFilePath\" : \"C:\\\\Données\\\\été.db\",\n  \"Unknown\": [1, 2] }";
        using (var services = CreateServices())
        {
            Assert.Null(await PrepareAsync(services));
            Assert.Empty(await GetRepository(services).GetAllAsync());

            var factory = services.GetRequiredService<IEntityFactory>();
            var database = factory.CreateDatabase(null, "Sales", "Main database",
                factory.CreateConnectionSettings("sqlite.database-analysis", json), null, factory.CreateDatabaseStructure([]));
            Assert.True(await GetRepository(services).AddAsync(database));
            Assert.NotNull(database.Id);
        }

        using var restarted = CreateServices();
        Assert.Null(await PrepareAsync(restarted));
        var saved = Assert.Single(await GetRepository(restarted).GetAllAsync());
        Assert.Equal(1, saved.Id);
        Assert.Equal("Sales", saved.Name);
        Assert.Equal("Main database", saved.Description);
        Assert.Equal("sqlite.database-analysis", saved.ConnectionSettings?.ContributionId);
        Assert.Equal(json, saved.ConnectionSettings?.ConnectionSettingsJson);
        Assert.Empty(saved.Structure.Schemas);
    }

    [Fact]
    public async Task ConnectionSettingsAreNotReadableInTheFile()
    {
        using var services = CreateServices();
        await PrepareAsync(services);
        var factory = services.GetRequiredService<IEntityFactory>();
        await GetRepository(services).AddAsync(factory.CreateDatabase(null, "Sales", null,
            factory.CreateConnectionSettings("module", "{\"Password\":\"MySecret\"}"), null, factory.CreateDatabaseStructure([])));

        Assert.DoesNotContain("MySecret", await File.ReadAllTextAsync(DatabasePath, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task UnreadableConnectionSettingsDoNotHideTheOtherDatabases()
    {
        using var services = CreateServices();
        await PrepareAsync(services);
        var factory = services.GetRequiredService<IEntityFactory>();
        foreach (var name in new[] { "First", "Second" })
        {
            await GetRepository(services).AddAsync(factory.CreateDatabase(null, name, null,
                factory.CreateConnectionSettings("module", "{}"), null, factory.CreateDatabaseStructure([])));
        }
        Execute(DatabasePath, "UPDATE Databases SET ProtectedConnectionSettings = 'AAAA' WHERE Name = 'First'");

        var databases = await GetRepository(services).GetAllAsync();

        // The type of the database is still known, so the user can enter the settings again.
        var unreadable = databases.Single(database => database.Name == "First").ConnectionSettings!;
        Assert.Equal(("module", null), (unreadable.ContributionId, unreadable.ConnectionSettingsJson));
        Assert.Equal("{}", databases.Single(database => database.Name == "Second").ConnectionSettings?.ConnectionSettingsJson);
        var logger = (TestLogger)services.GetRequiredService<ILogger>();
        Assert.Contains("settings of 'First' cannot be read", Assert.Single(logger.Messages));
    }

    [Fact]
    public async Task UpToDateDatabaseIsNotCopiedOrChanged()
    {
        await CreateDatabaseAsync();
        var before = await File.ReadAllBytesAsync(DatabasePath, TestContext.Current.CancellationToken);

        await CreateDatabaseAsync();

        Assert.Equal(before, await File.ReadAllBytesAsync(DatabasePath, TestContext.Current.CancellationToken));
        Assert.Empty(GetCopies());
    }

    [Fact]
    public async Task OlderDatabaseIsCopiedThenUpdatedWithItsContent()
    {
        await CreateDatabaseAsync("Sales");

        Assert.Null(await new NextVersionStorage(Settings).PrepareAsync());

        Assert.Equal("Sales", Read(DatabasePath, "SELECT Name FROM Databases WHERE Notes IS NULL"));
        var copy = Assert.Single(GetCopies());
        Assert.Equal("Sales", Read(copy, "SELECT Name FROM Databases"));
        Assert.Equal(0L, Read(copy, "SELECT COUNT(*) FROM pragma_table_info('Databases') WHERE name = 'Notes'"));
    }

    [Fact]
    public async Task NewerDatabaseIsRefusedAndUnchanged()
    {
        Assert.Null(await new NextVersionStorage(Settings).PrepareAsync());
        var before = await File.ReadAllBytesAsync(DatabasePath, TestContext.Current.CancellationToken);
        using var services = CreateServices();

        Assert.Contains("newer version", await PrepareAsync(services));

        Assert.Equal(before, await File.ReadAllBytesAsync(DatabasePath, TestContext.Current.CancellationToken));
        Assert.Empty(GetCopies());
        await Assert.ThrowsAsync<InvalidOperationException>(() => GetRepository(services).GetAllAsync());
    }

    [Fact]
    public async Task DatabaseOfAnotherApplicationIsRefusedAndUnchanged()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        Execute(DatabasePath, "CREATE TABLE Customers (Id INTEGER)");
        var before = await File.ReadAllBytesAsync(DatabasePath, TestContext.Current.CancellationToken);
        using var services = CreateServices();

        Assert.Contains("not a database of this application", await PrepareAsync(services));

        Assert.Equal(before, await File.ReadAllBytesAsync(DatabasePath, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task LockedDatabaseIsReportedAndItsLockIsKept()
    {
        await CreateDatabaseAsync();
        Execute(DatabasePath, """
            CREATE TABLE IF NOT EXISTS __EFMigrationsLock (Id INTEGER NOT NULL PRIMARY KEY, Timestamp TEXT NOT NULL);
            INSERT INTO __EFMigrationsLock VALUES (1, '2026-01-01');
            """);
        var storage = new NextVersionStorage(Settings) { UpdateTimeout = TimeSpan.FromMilliseconds(200) };

        Assert.Contains("locked", await storage.PrepareAsync());

        Assert.Equal(1L, Read(DatabasePath, "SELECT COUNT(*) FROM __EFMigrationsLock"));
    }

    [Fact]
    public async Task UnusableLocationIsReportedThenAnotherOneCanBeUsed()
    {
        var validPath = DatabasePath;
        Directory.CreateDirectory(Folder);
        Settings.DatabasePath = Path.Combine(Folder, "text.db");
        await File.WriteAllTextAsync(DatabasePath, new string('x', 2000), TestContext.Current.CancellationToken);
        using var services = CreateServices();
        Assert.Contains("could not be opened", await PrepareAsync(services));

        Settings.DatabasePath = " ";
        Assert.Contains("missing", await PrepareAsync(services));

        Settings.DatabasePath = validPath;
        Assert.Null(await PrepareAsync(services));
        Assert.Empty(await GetRepository(services).GetAllAsync());
    }

    [Fact]
    public async Task NameUsedWithAnotherCaseIsRefusedByTheDatabase()
    {
        using var services = CreateServices();
        await PrepareAsync(services);
        Assert.True(await GetRepository(services).AddAsync(CreateDatabase(services, "Sales")));

        var duplicate = CreateDatabase(services, "SALES");
        Assert.False(await GetRepository(services).AddAsync(duplicate));

        Assert.Null(duplicate.Id);
        Assert.Single(await GetRepository(services).GetAllAsync());
    }

    [Fact]
    public void EveryModelChangeHasItsMigration()
    {
        using var context = new DesignTimeDbContextFactory().CreateDbContext([]);
        Assert.False(context.Database.HasPendingModelChanges(),
            "The model changed. Add a migration with the command described in Persistance.md.");
    }

    private ServiceProvider CreateServices()
    {
        var services = new ServiceCollection().Initialize(InterfaceTypeEnum.Wpf);
        services.AddSingleton<ISettingsStorage>(Settings);
        services.AddSingleton<ILogger, TestLogger>();
        return services.BuildServiceProvider();
    }

    private async Task CreateDatabaseAsync(string? name = null)
    {
        using var services = CreateServices();
        Assert.Null(await PrepareAsync(services));
        if (name is not null)
            Assert.True(await GetRepository(services).AddAsync(CreateDatabase(services, name)));
    }

    private static Task<string?> PrepareAsync(IServiceProvider services) =>
        services.GetRequiredService<IApplicationStorage>().PrepareAsync();

    private static IDatabaseRepository GetRepository(IServiceProvider services) =>
        services.GetRequiredService<IDatabaseRepository>();

    private static IDatabase CreateDatabase(IServiceProvider services, string name)
    {
        var factory = services.GetRequiredService<IEntityFactory>();
        return factory.CreateDatabase(null, name, null, null, null, factory.CreateDatabaseStructure([]));
    }

    private string[] GetCopies() => Directory.GetFiles(Path.GetDirectoryName(DatabasePath)!, "*.bak");

    private static void Execute(string path, string sql) => Read(path, sql);

    private static object? Read(string path, string sql)
    {
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }
}
