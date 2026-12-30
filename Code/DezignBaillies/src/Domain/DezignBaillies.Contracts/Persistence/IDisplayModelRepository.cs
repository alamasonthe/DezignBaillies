using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Display;

namespace DezignBaillies.Contracts.Persistence;

/// <summary>The model of a database is created, renamed and removed with it, by <see cref="IDatabaseRepository"/>.</summary>
public interface IDisplayModelRepository
{
    /// <summary>Returns all the models. Their databases have no connection settings and no structure.</summary>
    Task<IList<IDisplayModel>> GetAllAsync();

    /// <summary>Changes the model of a database. The previous one is deleted when nothing keeps it any more.</summary>
    Task UseAsync(IDatabase database, IDisplayModel model);

    /// <summary>Returns the settings of the model that a database uses, or null when they were never saved.</summary>
    Task<IDisplaySettings?> GetSettingsAsync(IDatabase database);

    Task SaveSettingsAsync(IDatabase database, IDisplaySettings settings);
}
