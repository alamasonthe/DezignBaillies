using Bootstrap;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Modules;
using DezignBaillies.Contracts.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PersistenceSqlite.EF;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
public sealed class FavoriteTests : IDisposable
{
    private string Folder { get; set; } = Path.Combine(Path.GetTempPath(), $"DezignBaillies_{Guid.NewGuid():N}");
    private string DatabasePath => Path.Combine(Folder, "application.db");
    private ServiceProvider Services { get; set; }
    private IFavoriteRepository Favorites => Services.GetRequiredService<IFavoriteRepository>();
    private IDatabaseRepository Databases => Services.GetRequiredService<IDatabaseRepository>();
    private IDatabaseStructureRepository Structures => Services.GetRequiredService<IDatabaseStructureRepository>();
    private IEntityFactory Factory => Services.GetRequiredService<IEntityFactory>();

    public FavoriteTests()
    {
        Directory.CreateDirectory(Folder);
        var services = new ServiceCollection().Initialize(InterfaceTypeEnum.Wpf);
        services.AddSingleton<ISettingsRepository>(new TestSettings { DatabasePath = DatabasePath });
        services.AddSingleton<ILogger, TestLogger>();
        Services = services.BuildServiceProvider();
    }

    public void Dispose()
    {
        Services.Dispose();
        Directory.Delete(Folder, true);
    }

    [Fact]
    public async Task FavoritesSurviveANewAnalysis()
    {
        var database = await AddDatabaseAsync("Sales");
        await Favorites.AddAsync(database, ("dbo", "Orders", "Date"));
        await Favorites.AddAsync(database, ("sales", "O'Reilly; DROP TABLE x", "Name"));

        // The table disappears, then returns.
        await Structures.SaveAsync(database, Factory.CreateDatabaseStructure([], [], [], []), DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);
        Assert.Equal([("dbo", "Orders", "Date"), ("sales", "O'Reilly; DROP TABLE x", "Name")], (await Favorites.GetAllAsync(database)).Order());
    }

    [Fact]
    public async Task FavoriteIsSavedOnceForOneDatabaseThenRemoved()
    {
        var sales = await AddDatabaseAsync("Sales");
        var archives = await AddDatabaseAsync("Archives");
        await Favorites.AddAsync(sales, ("dbo", "Orders", "Date"));
        await Favorites.AddAsync(sales, ("dbo", "Orders", "Date"));
        await Favorites.AddAsync(sales, ("dbo", "Orders", "Name"));
        Assert.Empty(await Favorites.GetAllAsync(archives));

        await Favorites.RemoveAsync(archives, ("dbo", "Orders", "Date"));
        Assert.Equal(2, (await Favorites.GetAllAsync(sales)).Count);
        await Favorites.RemoveAsync(sales, ("dbo", "Orders", "Date"));
        await Favorites.RemoveAsync(sales, ("dbo", "Orders", "Date"));
        Assert.Equal(("dbo", "Orders", "Name"), Assert.Single(await Favorites.GetAllAsync(sales)));
    }

    [Fact]
    public async Task FavoriteOfAnotherApplicationDatabaseIsRefused()
    {
        var database = await AddDatabaseAsync("Sales");
        database.Name = "Other";
        foreach (var save in new[] { Favorites.AddAsync, Favorites.RemoveAsync })
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => save(database, ("dbo", "Orders", "Date")));
            Assert.Equal("The database is no longer in the application database.", error.Message);
        }
    }

    [Fact]
    public async Task DeletedDatabaseLosesItsFavorites()
    {
        var database = await AddDatabaseAsync("Sales");
        await Favorites.AddAsync(database, ("dbo", "Orders", "Date"));
        await Databases.DeleteAsync(database);
        await using var context = new ApplicationDbContext(new DbContextOptionsBuilder()
            .UseSqlite(ApplicationDbContext.GetConnectionString(DatabasePath)).Options);
        Assert.False(await context.FavoriteColumns.AnyAsync(TestContext.Current.CancellationToken));
    }

    private async Task<IDatabase> AddDatabaseAsync(string name)
    {
        Assert.Null(await Services.GetRequiredService<IApplicationStorage>().PrepareAsync());
        var database = Factory.CreateDatabase(null, name, null, null, null);
        Assert.True(await Databases.AddAsync(database));
        return database;
    }
}
