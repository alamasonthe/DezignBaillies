using Bootstrap;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PersistenceSqlite.EF;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
public sealed class PerspectiveTests : IDisposable
{
    private string Folder { get; set; } = Path.Combine(Path.GetTempPath(), $"DezignBaillies_{Guid.NewGuid():N}");
    private string DatabasePath => Path.Combine(Folder, "application.db");
    private ServiceProvider Services { get; set; }
    private IPerspectiveRepository Perspectives => Services.GetRequiredService<IPerspectiveRepository>();
    private IDatabaseRepository Databases => Services.GetRequiredService<IDatabaseRepository>();
    private IEntityFactory Factory => Services.GetRequiredService<IEntityFactory>();

    public PerspectiveTests()
    {
        Directory.CreateDirectory(Folder);
        var services = new ServiceCollection().Initialize(InterfaceTypeEnum.Wpf);
        services.AddSingleton<ISettingsService>(new TestSettings { DatabasePath = DatabasePath });
        services.AddSingleton<ILogger, TestLogger>();
        Services = services.BuildServiceProvider();
    }

    public void Dispose()
    {
        Services.Dispose();
        Directory.Delete(Folder, true);
    }

    [Fact]
    public async Task PerspectiveSurvivesANewAnalysis()
    {
        var database = await AddDatabaseAsync("Sales");
        var perspective = Factory.CreatePerspective(null, "Billing", [("sales", "Lines"), ("dbo", "O'Reilly; DROP TABLE x"), ("dbo", "Orders")]);
        Assert.True(await Perspectives.AddAsync(database, perspective));
        Assert.NotNull(perspective.Id);

        await Databases.SaveStructureAsync(database, Factory.CreateDatabaseStructure([]), DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);

        var saved = Assert.Single(await Perspectives.GetAllAsync(database));
        Assert.Equal((perspective.Id, "Billing"), (saved.Id, saved.Name));
        Assert.Equal(perspective.Tables, saved.Tables);
    }

    [Fact]
    public async Task NameIsUniqueInsideADatabaseOnly()
    {
        var sales = await AddDatabaseAsync("Sales");
        var archives = await AddDatabaseAsync("Archives");
        Assert.True(await Perspectives.AddAsync(sales, Factory.CreatePerspective(null, "Billing", [("dbo", "Orders")])));
        Assert.False(await Perspectives.AddAsync(sales, Factory.CreatePerspective(null, "BILLING", [("dbo", "Lines")])));
        Assert.True(await Perspectives.AddAsync(archives, Factory.CreatePerspective(null, "Billing", [("dbo", "Lines")])));
        Assert.Equal(("dbo", "Orders"), Assert.Single(Assert.Single(await Perspectives.GetAllAsync(sales)).Tables));
    }

    [Fact]
    public async Task PerspectiveIsReplacedThenDeleted()
    {
        var database = await AddDatabaseAsync("Sales");
        var stock = Factory.CreatePerspective(null, "Stock", [("dbo", "Items")]);
        var billing = Factory.CreatePerspective(null, "Billing", [("dbo", "Orders"), ("dbo", "Lines")]);
        await Perspectives.AddAsync(database, stock);
        await Perspectives.AddAsync(database, billing);

        // A refused name changes nothing, not even the tables.
        Assert.False(await Perspectives.UpdateAsync(database, Factory.CreatePerspective(billing.Id, "STOCK", [("dbo", "Other")])));
        Assert.Equal(billing.Tables, (await GetAsync(billing.Id)).Tables);

        IList<(string, string)> tables = [("dbo", "Lines"), ("dbo", "Payments"), ("dbo", "Orders")];
        Assert.True(await Perspectives.UpdateAsync(database, Factory.CreatePerspective(billing.Id, "BILLING", tables)));
        var saved = await GetAsync(billing.Id);
        Assert.Equal("BILLING", saved.Name);
        Assert.Equal(tables, saved.Tables);

        await Perspectives.DeleteAsync(database, billing);
        await Perspectives.DeleteAsync(database, billing);
        Assert.Equal("Stock", Assert.Single(await Perspectives.GetAllAsync(database)).Name);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Perspectives.UpdateAsync(database, billing));
        Assert.Equal("The perspective is no longer in the application database.", error.Message);

        async Task<IPerspective> GetAsync(int? id) => (await Perspectives.GetAllAsync(database)).Single(item => item.Id == id);
    }

    [Fact]
    public async Task PerspectiveOfAnotherApplicationDatabaseIsRefused()
    {
        var database = await AddDatabaseAsync("Sales");
        database.Name = "Other";
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Perspectives.AddAsync(database, Factory.CreatePerspective(null, "Billing", [("dbo", "Orders")])));
        Assert.Equal("The database is no longer in the application database.", error.Message);
    }

    [Fact]
    public async Task DeletedDatabaseLosesItsPerspectives()
    {
        var database = await AddDatabaseAsync("Sales");
        await Perspectives.AddAsync(database, Factory.CreatePerspective(null, "Billing", [("dbo", "Orders")]));

        await using var context = new ApplicationDbContext(new DbContextOptionsBuilder()
            .UseSqlite(ApplicationDbContext.GetConnectionString(DatabasePath)).Options);
        await context.Databases.ExecuteDeleteAsync(TestContext.Current.CancellationToken);
        Assert.False(await context.PerspectiveTables.AnyAsync(TestContext.Current.CancellationToken));
    }

    private async Task<IDatabase> AddDatabaseAsync(string name)
    {
        Assert.Null(await Services.GetRequiredService<IApplicationStorage>().PrepareAsync());
        var database = Factory.CreateDatabase(null, name, null, null, null, Factory.CreateDatabaseStructure([]));
        Assert.True(await Databases.AddAsync(database));
        return database;
    }
}
