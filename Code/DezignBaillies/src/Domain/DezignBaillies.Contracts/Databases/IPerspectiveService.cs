namespace DezignBaillies.Contracts.Databases;

public interface IPerspectiveService
{
    /// <summary>Returns the saved perspectives of a database, by name.</summary>
    Task<IList<IPerspective>> GetAllAsync(IDatabase database);

    /// <param name="name">Name of a new perspective.</param>
    /// <param name="tableCount">Number of its tables.</param>
    /// <param name="perspectives">Saved perspectives of the same database.</param>
    /// <returns>The reason why this perspective cannot be saved, or null.</returns>
    string? GetError(string name, int tableCount, IList<IPerspective> perspectives);

    /// <summary>Saves a new perspective. Its name is unique in the database.</summary>
    Task<(IPerspective? Perspective, string? ErrorMessage)> AddAsync(IDatabase database, string name, IList<ITable> tables);

    /// <summary>Returns the tables of a perspective that exist in a structure.</summary>
    IList<ITable> FindTables(IDatabaseStructure structure, IPerspective perspective);
}
