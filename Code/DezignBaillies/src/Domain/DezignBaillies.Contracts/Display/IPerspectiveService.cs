using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Contracts.Display;

public interface IPerspectiveService
{
    /// <summary>Returns the saved perspectives of the display model that a database uses, by name.</summary>
    Task<IList<IPerspective>> GetAllAsync(IDatabase database);

    /// <param name="name">Name of the perspective.</param>
    /// <param name="tableCount">Number of its tables.</param>
    /// <param name="perspectives">Other perspectives of the same database.</param>
    /// <returns>The reason why this perspective cannot be saved, or null.</returns>
    string? GetError(string name, int tableCount, IList<IPerspective> perspectives);

    /// <summary>Saves a perspective. Its name is unique in the display model.</summary>
    /// <param name="database">Database of the perspective.</param>
    /// <param name="previous">The perspective to replace, or null for a new one.</param>
    /// <param name="name">Name of the perspective.</param>
    /// <param name="tables">Its tables, even the ones that this database does not have.</param>
    /// <param name="favoriteColumns">Its favorite columns, even the ones of tables that it no longer contains.</param>
    Task<(IPerspective? Perspective, string? ErrorMessage)> SaveAsync(IDatabase database, IPerspective? previous, string name,
        IList<(string? SchemaName, string TableName)> tables, ISet<(string? SchemaName, string TableName, string ColumnName)> favoriteColumns);

    /// <summary>Saves at once whether a column is a favorite of a saved perspective.</summary>
    Task SaveFavoriteAsync(IDatabase database, IPerspective perspective, (string? SchemaName, string TableName, string ColumnName) column, bool isFavorite);

    /// <summary>Deletes a perspective, for all the databases that share it. The tables of the database are not affected.</summary>
    Task DeleteAsync(IDatabase database, IPerspective perspective);

    /// <summary>Returns the tables of a perspective that exist in a structure.</summary>
    IList<ITable> FindTables(IDatabaseStructure structure, IPerspective perspective);
}
