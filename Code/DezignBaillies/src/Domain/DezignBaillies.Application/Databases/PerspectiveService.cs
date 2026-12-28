using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;

namespace DezignBaillies.Application.Databases;

public class PerspectiveService : IPerspectiveService
{
    private IPerspectiveRepository _repository;
    private IEntityFactory _factory;

    public PerspectiveService(IPerspectiveRepository repository, IEntityFactory factory)
    {
        _repository = repository;
        _factory = factory;
    }

    public async Task<IList<IPerspective>> GetAllAsync(IDatabase database)
    {
        // The persistence may work synchronously, so the reading runs in the background.
        var perspectives = await Task.Run(() => _repository.GetAllAsync(database));
        return perspectives.OrderBy(perspective => perspective.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public string? GetError(string name, int tableCount, IList<IPerspective> perspectives)
    {
        return new DatabaseNaming(perspectives.Select(perspective => perspective.Name).ToList()).GetError(name)
            ?? (tableCount == 0 ? "Add at least one table." : null);
    }

    public async Task<(IPerspective? Perspective, string? ErrorMessage)> AddAsync(IDatabase database, string name, IList<ITable> tables)
    {
        var error = GetError(name, tables.Count, await GetAllAsync(database));
        if (error is not null)
            return (null, error);

        var perspective = _factory.CreatePerspective(null, name.Trim(), tables.Select(table => (table.SchemaName, table.Name)).ToList());
        return await Task.Run(() => _repository.AddAsync(database, perspective))
            ? (perspective, null)
            : (null, $"The name '{perspective.Name}' has just been used by another instance of the application.");
    }

    public IList<ITable> FindTables(IDatabaseStructure structure, IPerspective perspective)
    {
        var tables = structure.Schemas.SelectMany(schema => schema.Tables).ToDictionary(table => (table.SchemaName, table.Name));
        return perspective.Tables.Select(tables.GetValueOrDefault).OfType<ITable>().ToList();
    }
}
