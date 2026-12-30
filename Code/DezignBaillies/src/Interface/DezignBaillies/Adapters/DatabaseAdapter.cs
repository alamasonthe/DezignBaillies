using System.Globalization;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Display;
using DezignBaillies.ViewModels.Databases;

namespace DezignBaillies.Adapters;

/// <summary>Converts the saved databases into rows, with their details in words.</summary>
public static class DatabaseAdapter
{
    /// <param name="tableCounts">Number of tables of each analyzed database.</param>
    public static bool IsAnalyzed(IDatabase database, IDictionary<int, int> tableCounts) =>
        database.Id is { } id && tableCounts.ContainsKey(id);

    public static DatabaseItemViewModel CreateItem(IDatabase database, IDictionary<int, int> tableCounts, IDictionary<int, IDisplayModel> borrowedModels,
        IFeatureCatalog catalog, TimeZoneInfo timeZone)
    {
        var isAnalyzed = IsAnalyzed(database, tableCounts);
        var details = new List<string> { GetSource(database.ConnectionSettings, catalog) };
        details.Add(isAnalyzed ? StructureAdapter.GetTableText(tableCounts[database.Id!.Value]) : "Not analyzed");
        if (database.LastAnalyzedAt is { } date)
            details.Add($"Analyzed {GetLocalText(date, timeZone)}");
        if (database.Id is { } id && borrowedModels.TryGetValue(id, out var model))
            details.Add($"Display of {DisplayModelAdapter.GetSourceName(model)}");

        return new DatabaseItemViewModel
        {
            Database = database,
            Name = database.Name,
            Details = string.Join("  ·  ", details),
            IsAnalyzed = isAnalyzed
        };
    }

    // Short date and time, in the regional format of Windows.
    private static string GetLocalText(DateTimeOffset date, TimeZoneInfo timeZone) =>
        TimeZoneInfo.ConvertTime(date, timeZone).ToString("g", CultureInfo.CurrentCulture);

    private static string GetSource(IConnectionSettings? settings, IFeatureCatalog catalog) =>
        settings is null ? "No connection" : DatabaseAnalysisAdapter.GetLabel(catalog, settings.ContributionId);
}
