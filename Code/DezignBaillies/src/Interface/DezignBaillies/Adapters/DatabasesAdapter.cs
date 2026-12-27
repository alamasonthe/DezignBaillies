using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;

namespace DezignBaillies.Adapters;

public class DatabasesAdapter(IApplicationStorage storage, IDatabaseService databases, IFeatureCatalog catalog)
{
    /// <returns>The reason why databases cannot be saved, or null when everything is ready.</returns>
    public Task<string?> PrepareStorageAsync()
    {
        // SQLite opens files synchronously, so a slow drive would freeze the window.
        return Task.Run(storage.PrepareAsync);
    }

    public async Task<IList<DatabaseItemAdapter>> GetDatabasesAsync()
    {
        return (await databases.GetAllAsync())
            .Select(database => new DatabaseItemAdapter
            {
                Name = database.Name,
                Source = GetSource(database.ConnectionSettings)
            })
            .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public Task<IDatabaseNaming> GetNamingAsync() => databases.GetNamingAsync();

    public Task<string?> AddAsync(string name, IConnectionSettings settings) => databases.AddAsync(name, settings);

    private string GetSource(IConnectionSettings? settings)
    {
        if (settings is null)
            return "No connection";

        return catalog.DatabaseAnalyses.TryGetValue(settings.ContributionId, out var entry)
            ? entry.ContributionInfo.Label
            : settings.ContributionId;
    }
}
