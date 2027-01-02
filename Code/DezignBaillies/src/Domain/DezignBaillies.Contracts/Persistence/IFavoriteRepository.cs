using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Contracts.Persistence;

/// <summary>The favorite columns belong to the display model that the database uses.</summary>
public interface IFavoriteRepository
{
    /// <summary>Returns the favorite columns of a database, even the ones that no longer exist in it.</summary>
    Task<ISet<(string? SchemaName, string TableName, string ColumnName)>> GetAllAsync(IDatabase database);

    /// <summary>Saves a favorite column. Nothing happens when it is already saved.</summary>
    Task AddAsync(IDatabase database, (string? SchemaName, string TableName, string ColumnName) column);

    /// <summary>Removes a favorite column. Nothing happens when it is not saved.</summary>
    Task RemoveAsync(IDatabase database, (string? SchemaName, string TableName, string ColumnName) column);
}
