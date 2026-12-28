using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Contracts.Persistence;

public interface IDatabaseRepository
{
    /// <summary>Returns the saved databases without their structure.</summary>
    Task<IList<IDatabase>> GetAllAsync();

    /// <summary>Returns the number of tables by database identifier. Databases never analyzed are absent.</summary>
    Task<IDictionary<int, int>> GetTableCountsAsync();

    /// <summary>Saves a new database with its connection settings and sets its identifier.</summary>
    /// <returns>False when the name is already used.</returns>
    Task<bool> AddAsync(IDatabase database);

    /// <summary>Replaces the structure of a database and the date of its analysis, completely or not at all.</summary>
    Task SaveStructureAsync(IDatabase database, IDatabaseStructure structure, DateTimeOffset analyzedAt, CancellationToken cancellationToken);

    /// <summary>Returns the saved structure of a database, or null when it was never analyzed.</summary>
    Task<IDatabaseStructure?> GetStructureAsync(int databaseId);
}
