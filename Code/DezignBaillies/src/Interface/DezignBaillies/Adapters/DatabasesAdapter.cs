using System.Globalization;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;

namespace DezignBaillies.Adapters;

public class DatabasesAdapter(IApplicationStorage storage, IDatabaseService databases, IFeatureCatalog catalog, TimeProvider time)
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

        // The last analysis first. The analyzed databases without a known date come next, then the others.
        return (await databases.GetAllAsync())
            .OrderByDescending(database => database.LastAnalyzedAt)
            .ThenByDescending(database => IsAnalyzed(database, tableCounts))
            .ThenByDescending(database => database.Id)
            .Select(database => CreateItem(database, tableCounts))
            .ToList();
    }

    private static bool IsAnalyzed(IDatabase database, IDictionary<int, int> tableCounts) =>
        database.Id is { } id && tableCounts.ContainsKey(id);

    private DatabaseItemAdapter CreateItem(IDatabase database, IDictionary<int, int> tableCounts)
    {
        var isAnalyzed = IsAnalyzed(database, tableCounts);
        var details = new List<string> { GetSource(database.ConnectionSettings) };
        details.Add(isAnalyzed ? AnalysisAdapter.GetTableText(tableCounts[database.Id!.Value]) : "Not analyzed");
        if (database.LastAnalyzedAt is { } date)
            details.Add($"Analyzed {GetLocalText(date)}");

        return new DatabaseItemAdapter
        {
            Database = database,
            Name = database.Name,
            Details = string.Join("  ·  ", details),
            IsAnalyzed = isAnalyzed
        };
    }

    // Short date and time, in the regional format of Windows.
    private string GetLocalText(DateTimeOffset date) =>
        TimeZoneInfo.ConvertTime(date, time.LocalTimeZone).ToString("g", CultureInfo.CurrentCulture);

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
