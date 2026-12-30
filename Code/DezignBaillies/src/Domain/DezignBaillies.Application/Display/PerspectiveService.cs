using DezignBaillies.Application.Databases;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Persistence;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Display;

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

    public async Task<(IPerspective? Perspective, string? ErrorMessage)> SaveAsync(IDatabase database, IPerspective? previous, string name,
        IList<(string SchemaName, string TableName)> tables, ISet<(string SchemaName, string TableName, string ColumnName)> favoriteColumns)
    {
        var others = (await GetAllAsync(database)).Where(item => previous is null || item.Id != previous.Id).ToList();
        var error = GetError(name, tables.Count, others);
        if (error is not null)
            return (null, error);

        var perspective = _factory.CreatePerspective(previous?.Id, name.Trim(), tables, favoriteColumns);
        return await Task.Run(() => previous is null ? _repository.AddAsync(database, perspective) : _repository.UpdateAsync(database, perspective))
            ? (perspective, null)
            : (null, $"The name '{perspective.Name}' has just been used by another instance of the application.");
    }

    public Task SaveFavoriteAsync(IDatabase database, IPerspective perspective, (string SchemaName, string TableName, string ColumnName) column, bool isFavorite) =>
        Task.Run(() => isFavorite
            ? _repository.AddFavoriteAsync(database, perspective, column)
            : _repository.RemoveFavoriteAsync(database, perspective, column));

    public Task DeleteAsync(IDatabase database, IPerspective perspective) =>
        Task.Run(() => _repository.DeleteAsync(database, perspective));

    public IList<ITable> FindTables(IDatabaseStructure structure, IPerspective perspective)
    {
        var tables = structure.Schemas.SelectMany(schema => schema.Tables).ToDictionary(table => (table.SchemaName, table.Name));
        return perspective.Tables.Select(tables.GetValueOrDefault).OfType<ITable>().ToList();
    }
}
