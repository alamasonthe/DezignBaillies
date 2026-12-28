using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Contracts.Persistence;

public interface IPerspectiveRepository
{
    /// <summary>Returns the perspectives of a database with their tables.</summary>
    Task<IList<IPerspective>> GetAllAsync(IDatabase database);

    /// <summary>Saves a new perspective and sets its identifier.</summary>
    /// <returns>False when the name is already used in this database.</returns>
    Task<bool> AddAsync(IDatabase database, IPerspective perspective);
}
