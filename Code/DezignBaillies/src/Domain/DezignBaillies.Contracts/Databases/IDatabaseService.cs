namespace DezignBaillies.Contracts.Databases;

public interface IDatabaseService
{
    Task<IList<IDatabase>> GetAllAsync();

    /// <summary>Returns the naming rules, based on the names saved at this moment.</summary>
    Task<IDatabaseNaming> GetNamingAsync();

    /// <summary>Saves a new database under a unique name.</summary>
    /// <returns>The reason why the name is refused, or null when the database is saved.</returns>
    Task<string?> AddAsync(string name, IConnectionSettings connectionSettings);
}
