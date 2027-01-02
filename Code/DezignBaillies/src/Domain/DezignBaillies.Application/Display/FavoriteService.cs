using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Persistence;

namespace DezignBaillies.Application.Display;

public class FavoriteService : IFavoriteService
{
    private IFavoriteRepository _repository;

    public FavoriteService(IFavoriteRepository repository)
    {
        _repository = repository;
    }

    // The persistence may work synchronously, so it runs in the background.
    public Task<ISet<(string? SchemaName, string TableName, string ColumnName)>> GetAllAsync(IDatabase database) =>
        Task.Run(() => _repository.GetAllAsync(database));

    public Task SaveAsync(IDatabase database, (string? SchemaName, string TableName, string ColumnName) column, bool isFavorite) =>
        Task.Run(() => isFavorite ? _repository.AddAsync(database, column) : _repository.RemoveAsync(database, column));
}
