namespace DezignBaillies.Contracts.Databases;

public interface IDatabaseService
{
    /// <summary>Returns the saved databases without their structure.</summary>
    Task<IList<IDatabase>> GetAllAsync();

    /// <summary>Returns the number of tables by database identifier. Databases never analyzed are absent.</summary>
    Task<IDictionary<int, int>> GetTableCountsAsync();

    /// <summary>Returns the naming rules, based on the names saved at this moment.</summary>
    Task<IDatabaseNaming> GetNamingAsync();

    /// <summary>Saves a new database under a unique name.</summary>
    /// <returns>The saved database, or the reason why the name is refused.</returns>
    Task<(IDatabase? Database, string? ErrorMessage)> AddAsync(string name, IConnectionSettings connectionSettings);
}
