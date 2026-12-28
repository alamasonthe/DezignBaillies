using DezignBaillies.Adapters;
using DezignBaillies.Application;
using DezignBaillies.Application.Databases;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class PerspectivesAdapterTests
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
        Assert.Equal(("Perspectives", false, false), (perspectives.Title, perspectives.IsCreating, tables[0].CanAdd));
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
        perspectives.Remove(tables[2]);
        Assert.Equal(("Perspectives (2)", true, "", true), (perspectives.Title, perspectives.CanSave, perspectives.Message, perspectives.HasChanges));
        Assert.Equal([false, false, true], tables.Select(table => table.CanAdd));

        await perspectives.SaveAsync();
        Assert.Equal([("dbo", "Lines"), ("dbo", "Orders")], Repository.Saved[^1].Tables);
        Assert.Equal(["Billing", "Stock"], perspectives.Items.Select(item => item.Name));
        Assert.Equal(["Billing"], Opened);
        Assert.Equal((false, false, "", 0), (perspectives.IsCreating, perspectives.HasChanges, perspectives.Name, perspectives.Tables.Count));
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
        Assert.Equal((true, true, 1), (perspectives.IsCreating, perspectives.CanSave, perspectives.Tables.Count));

        // The message disappears with the next change.
        Repository.Error = null;
        perspectives.Name = "Billing 2";
        Assert.Equal("", perspectives.Message);
        perspectives.Cancel();
        Assert.Empty(perspectives.Tables);
        Assert.Empty(Opened);
    }

    [Fact]
    public async Task UnreadablePerspectivesAreExplained()
    {
        Repository.Error = "The database is locked.";
        var perspectives = await CreateAsync([]);
        Assert.Equal("The perspectives could not be read: The database is locked.", perspectives.ListMessage);
    }

    [Fact]
    public async Task MissingTablesLeaveTheNewPerspectiveAfterAnAnalysis()
    {
        var tables = CreateTables("Orders", "Lines");
        var perspectives = await CreateAsync(tables);
        perspectives.Start();
        perspectives.Name = "Billing";
        perspectives.Add(tables[0]);
        perspectives.Add(tables[1]);

        var renewed = CreateTables("Items", "Lines");
        perspectives.RenewTables(renewed);
        Assert.Same(renewed[1], Assert.Single(perspectives.Tables));
        Assert.Equal("1 table no longer exists and was removed.", perspectives.Message);
        Assert.True(perspectives.CanSave);
        Assert.Equal([true, false], renewed.Select(table => table.CanAdd));
    }

    private async Task<PerspectivesAdapter> CreateAsync(IList<TableItemAdapter> tables)
    {
        var database = Factory.CreateDatabase(1, "Sales", null, null, null, Factory.CreateDatabaseStructure([]));
        var perspectives = new PerspectivesAdapter(database, new ServiceStub(Repository));
        perspectives.Opened += item => Opened.Add(item.Name);
        await perspectives.LoadAsync();
        perspectives.RenewTables(tables);
        return perspectives;
    }

    private IList<TableItemAdapter> CreateTables(params string[] names) => names
        .Select(name => new TableItemAdapter { Name = name, Id = name, Table = Factory.CreateTable("dbo", name, [], null, []) })
        .ToList();

    // The real rules, without the reading in the background.
    internal class ServiceStub(RepositoryStub repository) : IPerspectiveService
    {
        private PerspectiveService Rules { get; set; } = new(repository, new EntityFactory());

        public Task<IList<IPerspective>> GetAllAsync(IDatabase database) => repository.GetAllAsync(database);

        public string? GetError(string name, int tableCount, IList<IPerspective> perspectives) => Rules.GetError(name, tableCount, perspectives);

        public async Task<(IPerspective? Perspective, string? ErrorMessage)> AddAsync(IDatabase database, string name, IList<ITable> tables)
        {
            var perspective = new EntityFactory().CreatePerspective(null, name.Trim(), tables.Select(table => (table.SchemaName, table.Name)).ToList());
            await repository.GetAllAsync(database);
            await repository.AddAsync(database, perspective);
            return (perspective, null);
        }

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
    }
}
