using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Contracts.Structure;

public interface IDatabaseStructureService
{
    /// <summary>
    /// Analyzes a saved database and saves its structure, without blocking the caller.
    /// Analyses run one after the other, in the order of the calls.
    /// </summary>
    /// <param name="started">Called when the analysis leaves the queue.</param>
    /// <returns>The saved structure.</returns>
    Task<IDatabaseStructure> GetStructureAsync(IDatabase database, Action started, CancellationToken cancellationToken);

    /// <summary>Reads the saved structure of an analyzed database, without blocking the caller.</summary>
    Task<IDatabaseStructure> LoadAsync(IDatabase database);

    /// <summary>Returns the number of tables by database identifier. Databases never analyzed are absent.</summary>
    Task<IDictionary<int, int>> GetTableCountsAsync();
}
