using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Contracts.Persistence;

public interface IDatabaseRepository
{
    Task<IList<IDatabase>> GetAllAsync();

    /// <summary>Saves a new database with its connection settings and sets its identifier.</summary>
    /// <returns>False when the name is already used.</returns>
    Task<bool> AddAsync(IDatabase database);
}
