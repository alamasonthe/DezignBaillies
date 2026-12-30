using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Persistence;

namespace DezignBaillies.Application.Display;

public class FavoriteService : IFavoriteService
{
    private IFavoriteStorage _storage;

    public FavoriteService(IFavoriteStorage storage)
    {
        _storage = storage;
    }

    // The persistence may work synchronously, so it runs in the background.
    public Task<ISet<(string SchemaName, string TableName, string ColumnName)>> GetAllAsync(IDatabase database) =>
        Task.Run(() => _storage.GetAllAsync(database));

    public Task SaveAsync(IDatabase database, (string SchemaName, string TableName, string ColumnName) column, bool isFavorite) =>
        Task.Run(() => isFavorite ? _storage.AddAsync(database, column) : _storage.RemoveAsync(database, column));
}
