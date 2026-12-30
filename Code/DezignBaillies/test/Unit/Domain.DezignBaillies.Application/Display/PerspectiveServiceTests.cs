using DezignBaillies.Application;
using DezignBaillies.Application.Display;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Persistence;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class PerspectiveServiceTests
{
    private EntityFactory Factory { get; set; } = new();
    private ISet<(string SchemaName, string TableName, string ColumnName)> NoFavorites { get; set; } = new HashSet<(string SchemaName, string TableName, string ColumnName)>();
    private RepositoryStub Repository { get; set; } = new();
    private PerspectiveService Service => new(Repository, Factory);
    private IDatabase Database => Factory.CreateDatabase(1, "Sales", null, null, null, Factory.CreateDatabaseStructure([]));

    [Theory]
    [InlineData(" ", 1, "Enter a name.")]
    [InlineData(" BILLING ", 1, "The name 'BILLING' is already used.")]
    [InlineData("Stock", 0, "Add at least one table.")]
    [InlineData("Stock", 1, null)]
    public async Task InvalidPerspectiveIsRefusedWithAReason(string name, int tableCount, string? expected)
    {
        Repository.Saved.Add(Factory.CreatePerspective(1, "Billing", [("dbo", "Orders")]));
        Assert.Equal(expected, Service.GetError(name, tableCount, Repository.Saved));

        var tables = Enumerable.Range(0, tableCount).Select(index => ("dbo", $"T{index}")).ToList();
        var (perspective, error) = await Service.SaveAsync(Database, null, name, tables, NoFavorites);
        Assert.Equal(expected, error);
        Assert.Equal(expected is null, perspective is not null);
        Assert.Equal(expected is null ? 2 : 1, Repository.Saved.Count);
    }

    [Fact]
    public async Task NameUsedByAnotherInstanceIsExplained()
    {
        Repository.IsNameTaken = true;
        var (perspective, error) = await Service.SaveAsync(Database, null, "Billing", [("dbo", "Orders")], NoFavorites);
        Assert.Null(perspective);
        Assert.Equal("The name 'Billing' has just been used by another instance of the application.", error);
    }

    [Fact]
    public async Task ReplacedPerspectiveKeepsItsIdentity()
    {
        var billing = Factory.CreatePerspective(1, "Billing", [("dbo", "Orders")]);
        Repository.Saved.Add(billing);
        Repository.Saved.Add(Factory.CreatePerspective(2, "Stock", [("dbo", "Items")]));

        Assert.Equal("The name 'stock' is already used.", (await Service.SaveAsync(Database, billing, "stock", billing.Tables, NoFavorites)).ErrorMessage);
        var (perspective, error) = await Service.SaveAsync(Database, billing, " BILLING ", [("dbo", "Lines")], NoFavorites);
        Assert.Null(error);
        Assert.Equal((1, "BILLING"), (perspective!.Id, perspective.Name));
        Assert.Equal(["BILLING", "Stock"], Repository.Saved.Select(item => item.Name));

        await Service.DeleteAsync(Database, perspective);
        Assert.Equal("Stock", Assert.Single(Repository.Saved).Name);
    }

    [Fact]
    public void TablesAreFoundBySchemaAndNameInTheChosenOrder()
    {
        var structure = Factory.CreateDatabaseStructure([
            Factory.CreateSchema(1, "dbo", [Factory.CreateTable("dbo", "Orders", [], null, []), Factory.CreateTable("dbo", "Lines", [], null, [])], [], [], []),
            Factory.CreateSchema(2, "old", [Factory.CreateTable("old", "Orders", [], null, [])], [], [], [])]);
        var perspective = Factory.CreatePerspective(1, "Billing", [("old", "Orders"), ("dbo", "Missing"), ("dbo", "Lines")]);

        Assert.Equal([structure.Schemas[1].Tables[0], structure.Schemas[0].Tables[1]], Service.FindTables(structure, perspective));
    }

    [Fact]
    public async Task FavoritesAreSavedWithThePerspectiveThenOneByOne()
    {
        var favorites = new HashSet<(string SchemaName, string TableName, string ColumnName)> { ("dbo", "Orders", "Date"), ("dbo", "Removed", "Name") };
        var (perspective, _) = await Service.SaveAsync(Database, null, "Billing", [("dbo", "Orders")], favorites);
        Assert.Equal(favorites, Assert.Single(Repository.Saved).FavoriteColumns);

        await Service.SaveFavoriteAsync(Database, perspective!, ("dbo", "Orders", "Total"), true);
        await Service.SaveFavoriteAsync(Database, perspective!, ("dbo", "Orders", "Date"), false);
        Assert.Equal([("dbo", "Orders", "Total"), ("dbo", "Removed", "Name")], Repository.Saved[0].FavoriteColumns.Order());
    }

    private class RepositoryStub : IPerspectiveRepository
    {
        public IList<IPerspective> Saved { get; set; } = [];
        public bool IsNameTaken { get; set; }

        public Task<IList<IPerspective>> GetAllAsync(IDatabase database) => Task.FromResult<IList<IPerspective>>(Saved.ToList());

        public Task<bool> AddAsync(IDatabase database, IPerspective perspective)
        {
            if (!IsNameTaken)
                Saved.Add(perspective);
            return Task.FromResult(!IsNameTaken);
        }

        public Task<bool> UpdateAsync(IDatabase database, IPerspective perspective)
        {
            Saved[Saved.Index().Single(item => item.Item.Id == perspective.Id).Index] = perspective;
            return Task.FromResult(true);
        }

        public Task AddFavoriteAsync(IDatabase database, IPerspective perspective, (string SchemaName, string TableName, string ColumnName) column) => ChangeAsync(perspective, column, true);

        public Task RemoveFavoriteAsync(IDatabase database, IPerspective perspective, (string SchemaName, string TableName, string ColumnName) column) => ChangeAsync(perspective, column, false);

        private Task ChangeAsync(IPerspective perspective, (string SchemaName, string TableName, string ColumnName) column, bool isFavorite)
        {
            var saved = Saved.Single(item => item.Id == perspective.Id).FavoriteColumns;
            Assert.True(isFavorite ? saved.Add(column) : saved.Remove(column));
            return Task.CompletedTask;
        }

        public Task DeleteAsync(IDatabase database, IPerspective perspective)
        {
            Saved.Remove(perspective);
            return Task.CompletedTask;
        }
    }
}
