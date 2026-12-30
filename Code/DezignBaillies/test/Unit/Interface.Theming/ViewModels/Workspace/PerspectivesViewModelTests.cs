using DezignBaillies.Application.Display;
using DezignBaillies.ViewModels.Workspace;
using DezignBaillies.Application;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.Contracts.Persistence;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class PerspectivesViewModelTests
{
    private EntityFactory Factory { get; set; } = new();
    private RepositoryStub Repository { get; set; } = new();
    private IList<string> Opened { get; set; } = [];

    [Fact]
    public async Task NewPerspectiveIsSavedThenOpened()
    {
        Repository.Saved.Add(Factory.CreatePerspective(1, "Stock", [("dbo", "Items")]));
        var tables = CreateTables("Orders", "Lines", "Items");
        var perspectives = await CreateAsync(tables);
        Assert.Equal(("Perspectives", false, false), (perspectives.Title, perspectives.IsEditing, tables[0].CanAdd));
        perspectives.Add(tables[0]);
        Assert.Empty(perspectives.Tables);

        perspectives.Start();
        Assert.False(perspectives.HasChanges);
        perspectives.Name = "stock";
        Assert.Equal((false, "The name 'stock' is already used."), (perspectives.CanSave, perspectives.Message));
        perspectives.Name = " Billing ";
        Assert.Equal((false, "Add at least one table."), (perspectives.CanSave, perspectives.Message));

        perspectives.Add(tables[1]);
        perspectives.Add(tables[1]);
        perspectives.Add(tables[2]);
        perspectives.Add(tables[0]);
        perspectives.Remove(perspectives.Tables[1]);
        Assert.Equal(("Perspectives (2)", true, "", true), (perspectives.Title, perspectives.CanSave, perspectives.Message, perspectives.HasChanges));
        Assert.Equal([false, false, true], tables.Select(table => table.CanAdd));

        await perspectives.SaveAsync();
        Assert.Equal([("dbo", "Lines"), ("dbo", "Orders")], Repository.Saved[^1].Tables);
        Assert.Equal(["Billing", "Stock"], perspectives.Items.Select(item => item.Name));
        Assert.Equal(["Billing"], Opened);
        Assert.Equal((false, false, "", 0), (perspectives.IsEditing, perspectives.HasChanges, perspectives.Name, perspectives.Tables.Count));
    }

    [Fact]
    public async Task FailureKeepsTheNewPerspective()
    {
        var tables = CreateTables("Orders");
        var perspectives = await CreateAsync(tables);
        perspectives.Start();
        perspectives.Name = "Billing";
        perspectives.Add(tables[0]);

        Repository.Error = "The disk is full.";
        await perspectives.SaveAsync();
        Assert.Equal("The perspective could not be saved: The disk is full.", perspectives.Message);
        Assert.Equal((true, true, 1), (perspectives.IsEditing, perspectives.CanSave, perspectives.Tables.Count));

        // The message disappears with the next change.
        Repository.Error = null;
        perspectives.Name = "Billing 2";
        Assert.Equal("", perspectives.Message);
        perspectives.Cancel();
        Assert.Empty(perspectives.Tables);
        Assert.Empty(Opened);
    }

    [Fact]
    public async Task SavedPerspectiveIsModified()
    {
        Repository.Saved.Add(Factory.CreatePerspective(1, "Stock", [("dbo", "Items")]));
        Repository.Saved.Add(Factory.CreatePerspective(2, "Billing", [("dbo", "Gone"), ("old", "Orders"), ("dbo", "Orders")]));
        var tables = CreateTables("Orders", "Lines");
        var perspectives = await CreateAsync(tables);
        perspectives.Edit(perspectives.Items[1]);
        Assert.Equal(["Billing"], Opened);
        Assert.Equal(("Billing", true, "", false), (perspectives.Name, perspectives.CanSave, perspectives.Message, perspectives.HasChanges));
        Assert.Equal([("Gone", true), ("old.Orders", true), ("Orders", false)], perspectives.Tables.Select(table => (table.Name, table.IsMissing)));
        Assert.Equal([false, true], tables.Select(table => table.CanAdd));

        // The same content is not a change.
        perspectives.Add(tables[1]);
        Assert.True(perspectives.HasChanges);
        perspectives.Remove(perspectives.Tables[3]);
        Assert.False(perspectives.HasChanges);
        perspectives.Name = "STOCK";
        Assert.Equal((false, "The name 'STOCK' is already used."), (perspectives.CanSave, perspectives.Message));
        Assert.Contains("changes to the perspective \"Billing\"", perspectives.DiscardQuestion);

        // The missing tables are kept, unless the user removes them.
        perspectives.Name = "Accounts";
        perspectives.Remove(perspectives.Tables[1]);
        perspectives.Add(tables[1]);
        await perspectives.SaveAsync();
        Assert.Equal(["Accounts", "Stock"], perspectives.Items.Select(item => item.Name));
        Assert.Equal((2, 2), (perspectives.Items[0].Perspective.Id, Repository.Saved.Count));
        Assert.Equal([("dbo", "Gone"), ("dbo", "Orders"), ("dbo", "Lines")], Repository.Saved.Single(item => item.Id == 2).Tables);
        Assert.Equal(["Billing", "Accounts"], Opened);

        // A displayed perspective is not drawn again, and a new one does not inherit from the previous edition.
        perspectives.Items[0].IsSelected = true;
        perspectives.Edit(perspectives.Items[0]);
        Assert.Equal(2, Opened.Count);
        perspectives.Toggle(tables[0]);
        Assert.Equal((false, true), (tables[0].IsAdded, tables[0].CanAdd));
        perspectives.Toggle(tables[0]);
        Assert.Equal((true, false), (tables[0].IsAdded, tables[0].CanAdd));

        // The saved version comes back.
        perspectives.Cancel();
        Assert.Equal("Accounts", Opened[2]);
        Assert.Equal((false, false), (tables[0].IsAdded, tables[0].CanAdd));
        perspectives.Start();
        Assert.Equal(("", 0, false), (perspectives.Name, perspectives.Tables.Count, perspectives.HasChanges));
        perspectives.Name = "Accounts";
        Assert.False(perspectives.CanSave);
    }

    [Fact]
    public async Task PerspectiveIsDeletedUnlessTheStorageFails()
    {
        Repository.Saved.Add(Factory.CreatePerspective(1, "Stock", [("dbo", "Items")]));
        var perspectives = await CreateAsync([]);
        var deleted = new List<string>();
        perspectives.Deleted += item => deleted.Add(item.Name);
        Repository.Error = "The disk is full.";
        Assert.Equal("The disk is full.", await perspectives.DeleteAsync(perspectives.Items[0]));
        Assert.Single(perspectives.Items);
        Assert.Empty(deleted);

        Repository.Error = null;
        Assert.Null(await perspectives.DeleteAsync(perspectives.Items[0]));
        Assert.Empty(Repository.Saved);
        Assert.Equal(["Stock"], deleted);
        Assert.Equal((0, "No perspectives yet."), (perspectives.Items.Count, perspectives.ListMessage));
    }

    [Fact]
    public async Task UnreadablePerspectivesAreExplained()
    {
        Repository.Error = "The database is locked.";
        var perspectives = await CreateAsync([]);
        Assert.Equal("The perspectives could not be read: The database is locked.", perspectives.ListMessage);
    }

    [Fact]
    public async Task MissingTablesStayInTheEditedPerspectiveAfterAnAnalysis()
    {
        var tables = CreateTables("Orders", "Lines");
        var perspectives = await CreateAsync(tables);
        perspectives.Start();
        perspectives.Name = "Billing";
        perspectives.Add(tables[0]);
        perspectives.Add(tables[1]);

        var renewed = CreateTables("Items", "Lines");
        perspectives.RenewTables(renewed);
        Assert.Equal([("Orders", null), ("Lines", renewed[1])], perspectives.Tables.Select(table => (table.Name, table.Table)));
        Assert.True(perspectives.CanSave);
        Assert.Equal([true, false], renewed.Select(table => table.CanAdd));
    }

    [Fact]
    public async Task FavoritesBelongToTheEdition()
    {
        Repository.Saved.Add(Factory.CreatePerspective(1, "Billing", [("dbo", "Orders"), ("dbo", "Lines")],
            new HashSet<(string SchemaName, string TableName, string ColumnName)> { ("dbo", "Orders", "Date") }));
        var perspectives = await CreateAsync(CreateTables("Orders", "Lines"));
        perspectives.Edit(perspectives.Items[0]);
        Assert.False(perspectives.HasChanges);
        perspectives.MarkFavorite(("dbo", "Lines", "Price"), true);
        Assert.True(perspectives.HasChanges);
        perspectives.Cancel();
        Assert.Empty(perspectives.FavoriteColumns);
        Assert.Equal(("dbo", "Orders", "Date"), Assert.Single(perspectives.Items[0].Perspective.FavoriteColumns));

        // The favorites of a removed table are kept.
        perspectives.Edit(perspectives.Items[0]);
        perspectives.MarkFavorite(("dbo", "Lines", "Price"), true);
        perspectives.Remove(perspectives.Tables[0]);
        await perspectives.SaveAsync();
        Assert.Equal([("dbo", "Lines", "Price"), ("dbo", "Orders", "Date")], Repository.Saved[0].FavoriteColumns.Order());
        Assert.Empty(perspectives.FavoriteColumns);
        Assert.Empty(Repository.FavoriteChanges);
    }

    private async Task<PerspectivesViewModel> CreateAsync(IList<TableItemViewModel> tables)
    {
        var database = Factory.CreateDatabase(1, "Sales", null, null, null, Factory.CreateDatabaseStructure([]));
        var perspectives = new PerspectivesViewModel(database, new ServiceStub(Repository), new DisplaySettingsViewModelTests.RepositoryStub().CreateService());
        perspectives.Opened += item => Opened.Add(item.Name);
        await perspectives.LoadAsync();
        perspectives.RenewTables(tables);
        return perspectives;
    }

    private IList<TableItemViewModel> CreateTables(params string[] names) => names
        .Select(name => new TableItemViewModel { Name = name, Id = name, Table = Factory.CreateTable("dbo", name, [], null, []) })
        .ToList();

    // The real rules, without the reading in the background.
    internal class ServiceStub(RepositoryStub repository) : IPerspectiveService
    {
        private PerspectiveService Rules { get; set; } = new(repository, new EntityFactory());

        public Task<IList<IPerspective>> GetAllAsync(IDatabase database) => repository.GetAllAsync(database);

        public string? GetError(string name, int tableCount, IList<IPerspective> perspectives) => Rules.GetError(name, tableCount, perspectives);

        public async Task<(IPerspective? Perspective, string? ErrorMessage)> SaveAsync(IDatabase database, IPerspective? previous, string name,
            IList<(string SchemaName, string TableName)> tables, ISet<(string SchemaName, string TableName, string ColumnName)> favoriteColumns)
        {
            var perspective = new EntityFactory().CreatePerspective(previous?.Id, name.Trim(), tables, favoriteColumns);
            await repository.GetAllAsync(database);
            await (previous is null ? repository.AddAsync(database, perspective) : repository.UpdateAsync(database, perspective));
            return (perspective, null);
        }

        public Task SaveFavoriteAsync(IDatabase database, IPerspective perspective, (string SchemaName, string TableName, string ColumnName) column, bool isFavorite) => isFavorite
            ? repository.AddFavoriteAsync(database, perspective, column)
            : repository.RemoveFavoriteAsync(database, perspective, column);

        public Task DeleteAsync(IDatabase database, IPerspective perspective) => repository.DeleteAsync(database, perspective);

        public IList<ITable> FindTables(IDatabaseStructure structure, IPerspective perspective) => Rules.FindTables(structure, perspective);
    }

    internal class RepositoryStub : IPerspectiveRepository
    {
        public IList<IPerspective> Saved { get; set; } = [];
        public string? Error { get; set; }

        public Task<IList<IPerspective>> GetAllAsync(IDatabase database) =>
            Error is null ? Task.FromResult<IList<IPerspective>>(Saved.ToList()) : throw new InvalidOperationException(Error);

        public Task<bool> AddAsync(IDatabase database, IPerspective perspective)
        {
            Saved.Add(perspective);
            return Task.FromResult(true);
        }

        public Task<bool> UpdateAsync(IDatabase database, IPerspective perspective)
        {
            Saved[Saved.Index().Single(item => item.Item.Id == perspective.Id).Index] = perspective;
            return Task.FromResult(true);
        }

        public Task AddFavoriteAsync(IDatabase database, IPerspective perspective, (string SchemaName, string TableName, string ColumnName) column) => ChangeAsync(perspective, column, true);

        public Task RemoveFavoriteAsync(IDatabase database, IPerspective perspective, (string SchemaName, string TableName, string ColumnName) column) => ChangeAsync(perspective, column, false);

        // The perspectives of the application are not copies, so only the requests are kept.
        public IList<(string Name, string ColumnName, bool IsFavorite)> FavoriteChanges { get; set; } = [];

        private Task ChangeAsync(IPerspective perspective, (string SchemaName, string TableName, string ColumnName) column, bool isFavorite)
        {
            FavoriteChanges.Add((perspective.Name, column.ColumnName, isFavorite));
            return Error is null ? Task.CompletedTask : throw new InvalidOperationException(Error);
        }

        public Task DeleteAsync(IDatabase database, IPerspective perspective)
        {
            if (Error is not null)
                throw new InvalidOperationException(Error);

            Saved.Remove(Saved.Single(item => item.Id == perspective.Id));
            return Task.CompletedTask;
        }
    }
}
