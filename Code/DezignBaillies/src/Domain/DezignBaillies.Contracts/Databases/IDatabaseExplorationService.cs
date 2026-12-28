namespace DezignBaillies.Contracts.Databases;

public interface IDatabaseExplorationService
{
    /// <summary>Numbers of levels that the user can choose.</summary>
    IList<int> AvailableLevels { get; set; }

    /// <summary>Returns the number of levels of the settings, or 2 when it is missing or invalid.</summary>
    Task<int> GetDefaultLevelsAsync();

    /// <summary>Reads the saved structure of an analyzed database, without blocking the caller.</summary>
    Task<IDatabaseStructure> LoadStructureAsync(IDatabase database);

    /// <summary>
    /// Tells whether a database has too many tables to be drawn without a request of the user.
    /// The limit comes from the settings. It is 50 tables when it is missing or invalid.
    /// </summary>
    Task<bool> IsLargeAsync(IDatabaseStructure structure);

    /// <summary>
    /// Returns a table and its neighbors: the tables it references and the tables that reference it,
    /// up to a number of levels.
    /// </summary>
    /// <param name="table">A table of this structure.</param>
    /// <returns>A new structure with only these tables and the foreign keys between them.</returns>
    IDatabaseStructure GetNeighborhood(IDatabaseStructure structure, ITable table, int levels);
}
