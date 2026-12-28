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
    /// Starts from a table and its neighbors: the tables it references and the tables that reference it,
    /// up to a number of levels.
    /// </summary>
    IExploration Start(ITable table, int levels);

    /// <summary>
    /// Adds the direct neighbors of a table, or removes the ones it added when it is already expanded.
    /// A table brought by another way stays.
    /// </summary>
    /// <returns>A new exploration, or null when this table has nothing to add or to remove.</returns>
    IExploration? Toggle(IDatabaseStructure structure, IExploration exploration, string tableId);

    /// <summary>Finds the same tables, by schema and name, in the structure of a new analysis.</summary>
    /// <returns>The exploration without the missing tables, or null when its start table is missing.</returns>
    IExploration? Renew(IDatabaseStructure structure, IExploration exploration);

    /// <summary>Returns the explored tables and the foreign keys between them, or the entire database without exploration.</summary>
    IDiagramContent GetContent(IDatabaseStructure structure, IExploration? exploration);
}
