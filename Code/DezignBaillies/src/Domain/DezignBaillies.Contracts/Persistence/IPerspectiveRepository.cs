using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Display;

namespace DezignBaillies.Contracts.Persistence;

/// <summary>The perspectives belong to the display model that the database uses.</summary>
public interface IPerspectiveRepository
{
    /// <summary>Returns the perspectives of a database with their tables and their favorite columns.</summary>
    Task<IList<IPerspective>> GetAllAsync(IDatabase database);

    /// <summary>Saves a new perspective and sets its identifier.</summary>
    /// <returns>False when the name is already used in this database.</returns>
    Task<bool> AddAsync(IDatabase database, IPerspective perspective);

    /// <summary>Replaces the name, the tables and the favorite columns of a saved perspective, all or nothing.</summary>
    /// <returns>False when the name is already used in this database.</returns>
    Task<bool> UpdateAsync(IDatabase database, IPerspective perspective);

    /// <summary>Saves a favorite column of a saved perspective. Nothing happens when it is already saved.</summary>
    Task AddFavoriteAsync(IDatabase database, IPerspective perspective, (string? SchemaName, string TableName, string ColumnName) column);

    /// <summary>Removes a favorite column of a perspective. Nothing happens when it is not saved.</summary>
    Task RemoveFavoriteAsync(IDatabase database, IPerspective perspective, (string? SchemaName, string TableName, string ColumnName) column);

    /// <summary>Deletes a perspective. Nothing happens when it no longer exists.</summary>
    Task DeleteAsync(IDatabase database, IPerspective perspective);
}
