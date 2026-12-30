using System.Globalization;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;
using DezignBaillies.ViewModels.Databases;

namespace DezignBaillies.Services;

public class DatabasesService(IApplicationStorage storage, IDatabaseService databases, IDisplayModelService displayModels, IFeatureCatalog catalog, TimeProvider time)
{
    /// <returns>The reason why databases cannot be saved, or null when everything is ready.</returns>
    public Task<string?> PrepareStorageAsync()
    {
        // SQLite opens files synchronously, so a slow drive would freeze the window.
        return Task.Run(storage.PrepareAsync);
    }

    public async Task<IList<DatabaseItemViewModel>> GetDatabasesAsync()
    {
        var tableCounts = await databases.GetTableCountsAsync();
        var borrowedModels = await displayModels.GetBorrowedAsync();

        // The last opened first. The versions that did not save the opening saved the analysis.
        // The analyzed databases without a known date come next, then the others.
        return (await databases.GetAllAsync())
            .OrderByDescending(database => database.LastOpenedAt ?? database.LastAnalyzedAt)
            .ThenByDescending(database => IsAnalyzed(database, tableCounts))
            .ThenByDescending(database => database.Id)
            .Select(database => CreateItem(database, tableCounts, borrowedModels))
            .ToList();
    }

    /// <returns>The databases, or no database and the reason of the failure.</returns>
    public async Task<(IList<DatabaseItemViewModel> Databases, string? Error)> TryGetDatabasesAsync()
    {
        try
        {
            return (await GetDatabasesAsync(), null);
        }
        catch (Exception error)
        {
            return ([], $"The databases could not be loaded: {error.Message}");
        }
    }

    private static bool IsAnalyzed(IDatabase database, IDictionary<int, int> tableCounts) =>
        database.Id is { } id && tableCounts.ContainsKey(id);

    private DatabaseItemViewModel CreateItem(IDatabase database, IDictionary<int, int> tableCounts, IDictionary<int, IDisplayModel> borrowedModels)
    {
        var isAnalyzed = IsAnalyzed(database, tableCounts);
        var details = new List<string> { GetSource(database.ConnectionSettings) };
        details.Add(isAnalyzed ? AnalysisService.GetTableText(tableCounts[database.Id!.Value]) : "Not analyzed");
        if (database.LastAnalyzedAt is { } date)
            details.Add($"Analyzed {GetLocalText(date)}");
        if (database.Id is { } id && borrowedModels.TryGetValue(id, out var model))
            details.Add($"Display of {DisplaySettingsViewModel.GetSourceName(model)}");

        return new DatabaseItemViewModel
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

    public Task<IDatabaseNaming> GetNamingAsync(IDatabase? edited = null) => databases.GetNamingAsync(edited);

    public Task<(IDatabase? Database, string? ErrorMessage)> AddAsync(string name, IConnectionSettings settings)
    {
        // SQLite waits synchronously while the structure of another database is being saved.
        return Task.Run(() => databases.AddAsync(name, settings));
    }

    /// <returns>The reason why the name is refused, or null when the database is saved.</returns>
    public Task<string?> UpdateAsync(IDatabase database, string name, IConnectionSettings settings) =>
        Task.Run(() => databases.UpdateAsync(database, name, settings));

    public Task RemoveAsync(IDatabase database) => Task.Run(() => databases.RemoveAsync(database));

    /// <returns>False when the date could not be saved. It only orders the list, so it is not worth a message.</returns>
    public async Task<bool> SaveOpeningAsync(IDatabase database)
    {
        try
        {
            await Task.Run(() => databases.SaveOpeningAsync(database));
            return true;
        }
        catch (Exception)
        {
            return false;
        }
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
