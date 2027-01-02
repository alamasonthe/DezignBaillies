using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Contracts.Persistence;

/// <summary>The databases that the user added to the application, with their connection. It says nothing about where they are saved.</summary>
public interface IDatabaseRepository
{
    Task<IList<IDatabase>> GetAllAsync();

    /// <summary>Saves a new database with its connection settings and sets its identifier.</summary>
    /// <returns>False when the name is already used.</returns>
    Task<bool> AddAsync(IDatabase database);

    /// <summary>Changes the name and the connection settings of a saved database, and nothing else.</summary>
    /// <returns>False when the name is already used.</returns>
    Task<bool> UpdateAsync(IDatabase database, string name, IConnectionSettings connectionSettings);

    /// <summary>Deletes a database with everything that was saved for it.</summary>
    Task DeleteAsync(IDatabase database);

    Task SaveOpeningAsync(IDatabase database, DateTimeOffset openedAt);
}
