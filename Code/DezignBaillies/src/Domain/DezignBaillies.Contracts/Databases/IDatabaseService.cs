namespace DezignBaillies.Contracts.Databases;

public interface IDatabaseService
{
    /// <summary>Returns the saved databases without their structure.</summary>
    Task<IList<IDatabase>> GetAllAsync();

    /// <summary>Returns the number of tables by database identifier. Databases never analyzed are absent.</summary>
    Task<IDictionary<int, int>> GetTableCountsAsync();

    /// <summary>Returns the naming rules, based on the names saved at this moment.</summary>
    /// <param name="edited">Database that may keep its name, or null for a new database.</param>
    Task<IDatabaseNaming> GetNamingAsync(IDatabase? edited = null);

    /// <summary>Saves a new database under a unique name.</summary>
    /// <returns>The saved database, or the reason why the name is refused.</returns>
    Task<(IDatabase? Database, string? ErrorMessage)> AddAsync(string name, IConnectionSettings connectionSettings);

    /// <summary>Changes the name and the connection of a database. Its analysis, its perspectives and its favorites stay.</summary>
    /// <returns>The reason why the name is refused, or null when the database is saved.</returns>
    Task<string?> UpdateAsync(IDatabase database, string name, IConnectionSettings connectionSettings);

    /// <summary>Forgets a database, with its analysis, and with its perspectives and its favorites unless another database uses them. The database itself is not changed.</summary>
    Task RemoveAsync(IDatabase database);

    /// <summary>Saves that the user has just opened a database.</summary>
    Task SaveOpeningAsync(IDatabase database);
}
