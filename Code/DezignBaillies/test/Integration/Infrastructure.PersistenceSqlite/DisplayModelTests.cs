using Bootstrap;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Modules;
using DezignBaillies.Contracts.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PersistenceSqlite.EF;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
public sealed class DisplayModelTests : IDisposable
{
    private string Folder { get; set; } = Path.Combine(Path.GetTempPath(), $"DezignBaillies_{Guid.NewGuid():N}");
    private string DatabasePath => Path.Combine(Folder, "application.db");
    private ServiceProvider Services { get; set; }
    private IDisplayModelRepository Models => Services.GetRequiredService<IDisplayModelRepository>();
    private IPerspectiveRepository Perspectives => Services.GetRequiredService<IPerspectiveRepository>();
    private IFavoriteRepository Favorites => Services.GetRequiredService<IFavoriteRepository>();
    private IDatabaseRepository Databases => Services.GetRequiredService<IDatabaseRepository>();
    private IEntityFactory Factory => Services.GetRequiredService<IEntityFactory>();

    public DisplayModelTests()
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
    public async Task LinkedDatabasesShareTheSameContentAndTheOwnOneReturnsAfterwards()
    {
        var production = await AddDatabaseAsync("Production");
        var development = await AddDatabaseAsync("Development");
        await AddPerspectiveAsync(production, "Billing");
        await Favorites.AddAsync(production, ("dbo", "Orders", "Date"));
        await AddPerspectiveAsync(development, "Own");

        await Models.UseAsync(development, await FindModelAsync("Production"));
        var billing = Assert.Single(await Perspectives.GetAllAsync(development));
        Assert.Equal(("dbo", "Orders", "Date"), Assert.Single(await Favorites.GetAllAsync(development)));

        // What a linked database changes is found again in the other one.
        billing.Name = "Invoices";
        Assert.True(await Perspectives.UpdateAsync(development, billing));
        await AddPerspectiveAsync(development, "Stock");
        await Favorites.RemoveAsync(development, ("dbo", "Orders", "Date"));
        Assert.Equal(["Invoices", "Stock"], await GetNamesAsync(production));
        Assert.Empty(await Favorites.GetAllAsync(production));

        Assert.Null(await Models.GetSettingsAsync(production));
        await Models.SaveSettingsAsync(development, Factory.CreateDisplaySettings(DiagramLayoutEnum.Vertical, false, [DiagramColumnMarkEnum.PerspectiveFavorite], DiagramColumnDisplayEnum.Keys));
        var settings = (await Models.GetSettingsAsync(production))!;
        Assert.Equal((DiagramLayoutEnum.Vertical, false, DiagramColumnDisplayEnum.Keys), (settings.Layout, settings.ShowTypes, settings.ColumnDisplay));
        Assert.Equal([DiagramColumnMarkEnum.PerspectiveFavorite], settings.Marks);

        await Models.UseAsync(development, await FindModelAsync("Development"));
        Assert.Null(await Models.GetSettingsAsync(development));
        Assert.Equal(["Own"], await GetNamesAsync(development));
        Assert.Equal(["Invoices", "Stock"], await GetNamesAsync(production));
    }

    [Fact]
    public async Task ModelStaysUntilItsLastUserLeaves()
    {
        var production = await AddDatabaseAsync("Production");
        var development = await AddDatabaseAsync("Development");
        await AddPerspectiveAsync(production, "Billing");
        await Models.UseAsync(development, await FindModelAsync("Production"));

        // The model follows the name of its database.
        var settings = Factory.CreateConnectionSettings("sqlite", "{}");
        Assert.True(await Databases.UpdateAsync(production, "Live", settings));
        production.Name = "Live";
        var model = await FindModelAsync("Live");
        Assert.Equal((production.Id, 2), (model.Owner?.Id, model.Databases.Count));

        await Databases.DeleteAsync(production);
        model = await FindModelAsync("Live");
        Assert.Equal((null, development.Id), (model.Owner, Assert.Single(model.Databases).Id));
        Assert.Equal(["Billing"], await GetNamesAsync(development));

        await Models.UseAsync(development, await FindModelAsync("Development"));
        Assert.Equal("Development", Assert.Single(await Models.GetAllAsync()).Name);
        Assert.Empty(await GetNamesAsync(development));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Models.UseAsync(development, model));
    }

    [Fact]
    public async Task EachDatabaseOfThePreviousVersionReceivesItsOwnModel()
    {
        await using (var context = new ApplicationDbContext(new DbContextOptionsBuilder()
            .UseSqlite(ApplicationDbContext.GetConnectionString(DatabasePath)).Options))
        {
            await context.Database.MigrateAsync("20261229202913_AddSpecificProperties", TestContext.Current.CancellationToken);
            await context.Database.ExecuteSqlRawAsync("""
                INSERT INTO Databases (Id, Name, IsAnalyzed) VALUES (3, 'Sales', 0), (8, 'Archives', 0);
                INSERT INTO Perspectives (Id, DatabaseId, Name) VALUES (1, 8, 'Billing'), (2, 3, 'Billing');
                INSERT INTO PerspectiveTables (PerspectiveId, Position, SchemaName, TableName) VALUES (1, 0, 'dbo', 'Orders');
                INSERT INTO PerspectiveFavoriteColumns (PerspectiveId, SchemaName, TableName, ColumnName) VALUES (1, 'dbo', 'Orders', 'Date');
                INSERT INTO FavoriteColumns (DatabaseId, SchemaName, TableName, ColumnName) VALUES (8, 'dbo', 'Orders', 'Total');
                """, TestContext.Current.CancellationToken);
        }

        Assert.Null(await Services.GetRequiredService<IApplicationStorage>().PrepareAsync());
        var archives = (await Databases.GetAllAsync()).Single(item => item.Name == "Archives");
        var billing = Assert.Single(await Perspectives.GetAllAsync(archives));
        Assert.Equal((("dbo", "Orders"), ("dbo", "Orders", "Date")), (Assert.Single(billing.Tables), Assert.Single(billing.FavoriteColumns)));
        Assert.Equal(("dbo", "Orders", "Total"), Assert.Single(await Favorites.GetAllAsync(archives)));
        Assert.Equal([("Archives", 8), ("Sales", 3)], (await Models.GetAllAsync()).OrderBy(model => model.Name).Select(model => (model.Name, model.Owner!.Id!.Value)));
    }

    private async Task<IDatabase> AddDatabaseAsync(string name)
    {
        Assert.Null(await Services.GetRequiredService<IApplicationStorage>().PrepareAsync());
        var database = Factory.CreateDatabase(null, name, null, null, null);
        Assert.True(await Databases.AddAsync(database));
        return database;
    }

    private async Task AddPerspectiveAsync(IDatabase database, string name) =>
        Assert.True(await Perspectives.AddAsync(database, Factory.CreatePerspective(null, name, [("dbo", "Orders")])));

    private async Task<IDisplayModel> FindModelAsync(string name) => (await Models.GetAllAsync()).Single(model => model.Name == name);

    private async Task<IEnumerable<string>> GetNamesAsync(IDatabase database) => (await Perspectives.GetAllAsync(database)).Select(item => item.Name).Order();
}
