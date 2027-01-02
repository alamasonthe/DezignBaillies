using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Persistence;

namespace TestSupport;

public class PerspectiveRepositoryStub : IPerspectiveRepository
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

    public Task AddFavoriteAsync(IDatabase database, IPerspective perspective, (string? SchemaName, string TableName, string ColumnName) column) => ChangeAsync(perspective, column, true);

    public Task RemoveFavoriteAsync(IDatabase database, IPerspective perspective, (string? SchemaName, string TableName, string ColumnName) column) => ChangeAsync(perspective, column, false);

    // The perspectives of the application are not copies, so only the requests are kept.
    public IList<(string Name, string ColumnName, bool IsFavorite)> FavoriteChanges { get; set; } = [];

    private Task ChangeAsync(IPerspective perspective, (string? SchemaName, string TableName, string ColumnName) column, bool isFavorite)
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
