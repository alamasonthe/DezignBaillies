using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Contracts.Persistence;

/// <summary>The structures read by the analyses. They are deleted with their database, by <see cref="IDatabaseRepository"/>.</summary>
public interface IDatabaseStructureRepository
{
    /// <summary>Replaces the structure of a database and the date of its analysis, completely or not at all.</summary>
    Task SaveAsync(IDatabase database, IDatabaseStructure structure, DateTimeOffset analyzedAt, CancellationToken cancellationToken);

    /// <summary>Returns the saved structure of a database, or null when it was never analyzed.</summary>
    Task<IDatabaseStructure?> GetAsync(int databaseId);

    /// <summary>Returns the number of tables by database identifier. Databases never analyzed are absent.</summary>
    Task<IDictionary<int, int>> GetTableCountsAsync();
}
