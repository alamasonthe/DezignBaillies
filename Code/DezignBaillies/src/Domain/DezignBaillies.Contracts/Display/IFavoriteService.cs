using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Contracts.Display;

/// <summary>
/// The favorite columns of the display model that a database uses, for all its diagrams. They are kept by name, so they survive an analysis.
/// A column that disappears is found again when it returns.
/// </summary>
public interface IFavoriteService
{
    Task<ISet<(string? SchemaName, string TableName, string ColumnName)>> GetAllAsync(IDatabase database);

    /// <summary>Saves whether a column is a favorite.</summary>
    Task SaveAsync(IDatabase database, (string? SchemaName, string TableName, string ColumnName) column, bool isFavorite);
}
