using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Display;

namespace TestSupport;

public class FavoriteServiceStub : IFavoriteService
{
    public ISet<(string? SchemaName, string TableName, string ColumnName)> Saved { get; set; } = new HashSet<(string? SchemaName, string TableName, string ColumnName)>();
    public string? Error { get; set; }
    public Task Saving { get; set; } = Task.CompletedTask;

    public Task<ISet<(string? SchemaName, string TableName, string ColumnName)>> GetAllAsync(IDatabase database) =>
        Error is null ? Task.FromResult<ISet<(string? SchemaName, string TableName, string ColumnName)>>(Saved.ToHashSet()) : throw new InvalidOperationException(Error);

    public async Task SaveAsync(IDatabase database, (string? SchemaName, string TableName, string ColumnName) column, bool isFavorite)
    {
        await Saving;
        if (Error is not null)
            throw new InvalidOperationException(Error);

        if (!(isFavorite ? Saved.Add(column) : Saved.Remove(column)))
            throw new InvalidOperationException("Nothing changes for this column.");
    }
}
