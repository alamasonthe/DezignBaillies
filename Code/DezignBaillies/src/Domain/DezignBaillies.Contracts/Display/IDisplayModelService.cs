using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Diagrams;

namespace DezignBaillies.Contracts.Display;

public interface IDisplayModelService
{
    /// <summary>
    /// Returns the models that a database can use: its own one first, then the ones that other databases of the same type use, by name.
    /// The current one contains this database.
    /// </summary>
    /// <param name="contributionId">Type of the database.</param>
    /// <param name="database">The database, or null when it is not saved yet.</param>
    Task<IList<IDisplayModel>> GetAvailableAsync(string contributionId, IDatabase? database);

    /// <summary>Returns the model of each database that does not use its own one, by database identifier.</summary>
    Task<IDictionary<int, IDisplayModel>> GetBorrowedAsync();

    /// <summary>Returns the names of the other databases that use the same model as this one.</summary>
    Task<IList<string>> GetSharedNamesAsync(IDatabase database);

    /// <summary>Whether nothing keeps a model any more when a database stops using it. Its content is then deleted.</summary>
    bool IsLostWithout(IDisplayModel model, IDatabase database);

    /// <summary>Changes the model of a database. The previous one is not modified.</summary>
    Task UseAsync(IDatabase database, IDisplayModel model);

    /// <summary>Returns the settings of the model that a database uses, or null when the user has never changed them.</summary>
    Task<IDisplaySettings?> GetSettingsAsync(IDatabase database);

    /// <summary>Saves the settings for all the databases that use the same model.</summary>
    Task SaveSettingsAsync(IDatabase database, IDiagramOptions options, ColumnDisplayEnum columnDisplay);
}
