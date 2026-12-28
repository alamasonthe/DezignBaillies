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
        var tableCounts = await databases.GetTableCountsAsync();
        return (await databases.GetAllAsync())
            .Select(database => CreateItem(database, tableCounts))
            .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private DatabaseItemAdapter CreateItem(IDatabase database, IDictionary<int, int> tableCounts)
    {
        var tableCount = 0;
        var isAnalyzed = database.Id is { } id && tableCounts.TryGetValue(id, out tableCount);
        return new DatabaseItemAdapter
        {
            Database = database,
            Name = database.Name,
            Source = GetSource(database.ConnectionSettings),
            Analysis = isAnalyzed ? AnalysisAdapter.GetTableText(tableCount) : "Not analyzed",
            IsAnalyzed = isAnalyzed
        };
    }

    public Task<IDatabaseNaming> GetNamingAsync() => databases.GetNamingAsync();

    public Task<(IDatabase? Database, string? ErrorMessage)> AddAsync(string name, IConnectionSettings settings)
    {
        // SQLite waits synchronously while the structure of another database is being saved.
        return Task.Run(() => databases.AddAsync(name, settings));
    }

    private string GetSource(IConnectionSettings? settings)
    {
        if (settings is null)
            return "No connection";

        return catalog.DatabaseAnalyses.TryGetValue(settings.ContributionId, out var entry)
            ? entry.ContributionInfo.Label
            : settings.ContributionId;
    }
}
