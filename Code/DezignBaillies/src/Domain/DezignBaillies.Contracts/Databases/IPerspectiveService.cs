namespace DezignBaillies.Contracts.Databases;

public interface IPerspectiveService
{
    /// <summary>Returns the saved perspectives of a database, by name.</summary>
    Task<IList<IPerspective>> GetAllAsync(IDatabase database);

    /// <param name="name">Name of the perspective.</param>
    /// <param name="tableCount">Number of its tables.</param>
    /// <param name="perspectives">Other perspectives of the same database.</param>
    /// <returns>The reason why this perspective cannot be saved, or null.</returns>
    string? GetError(string name, int tableCount, IList<IPerspective> perspectives);

    /// <summary>Saves a perspective. Its name is unique in the database.</summary>
    /// <param name="database">Database of the perspective.</param>
    /// <param name="previous">The perspective to replace, or null for a new one.</param>
    /// <param name="name">Name of the perspective.</param>
    /// <param name="tables">Its tables, even the ones that no longer exist in the database.</param>
    Task<(IPerspective? Perspective, string? ErrorMessage)> SaveAsync(IDatabase database, IPerspective? previous, string name,
        IList<(string SchemaName, string TableName)> tables);

    /// <summary>Deletes a perspective. The tables of the database are not affected.</summary>
    Task DeleteAsync(IDatabase database, IPerspective perspective);

    /// <summary>Returns the tables of a perspective that exist in a structure.</summary>
    IList<ITable> FindTables(IDatabaseStructure structure, IPerspective perspective);
}
