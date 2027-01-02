using System.Globalization;
using System.Text.RegularExpressions;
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
        IContributionCatalog catalog, TimeProvider time)
    {
        var isAnalyzed = IsAnalyzed(database, tableCounts);
        var details = new List<string> { GetSource(database.ConnectionSettings, catalog) };
        details.Add(isAnalyzed ? StructureAdapter.GetTableText(tableCounts[database.Id!.Value]) : "Structure not read");
        if (database.LastAnalyzedAt is { } date)
            details.Add($"Structure read {GetLocalText(date, time.LocalTimeZone)}");
        if (database.Id is { } id && borrowedModels.TryGetValue(id, out var model))
            details.Add($"Display of {DisplayModelAdapter.GetSourceName(model)}");

        return new DatabaseItemViewModel
        {
            Database = database,
            Name = database.Name,
            Details = string.Join("  ·  ", details),
            IsAnalyzed = isAnalyzed,
            ReadDateText = GetReadDateText(database.LastAnalyzedAt, time)
        };
    }

    /// <summary>When a structure was read, in the regional format of Windows.</summary>
    public static string GetAnalysisText(DateTimeOffset date, TimeProvider time)
    {
        var local = TimeZoneInfo.ConvertTime(date, time.LocalTimeZone);
        return $"Structure read on {local.ToString("d", CultureInfo.CurrentCulture)} at {local.ToString("t", CultureInfo.CurrentCulture)}";
    }

    // The regional format of Windows, without the year when it is the current one.
    private static string GetReadDateText(DateTimeOffset? date, TimeProvider time)
    {
        if (date is null)
            return "on an unknown date";

        var local = TimeZoneInfo.ConvertTime(date.Value, time.LocalTimeZone);
        var pattern = CultureInfo.CurrentCulture.DateTimeFormat.ShortDatePattern;
        if (local.Year == time.GetLocalNow().Year)
            pattern = Regex.Replace(pattern, @"^y+[^dM]*|[^dM]*y.*$", "");
        return $"on {local.ToString(pattern, CultureInfo.CurrentCulture)}";
    }

    // Short date and time, in the regional format of Windows.
    private static string GetLocalText(DateTimeOffset date, TimeZoneInfo timeZone) =>
        TimeZoneInfo.ConvertTime(date, timeZone).ToString("g", CultureInfo.CurrentCulture);

    private static string GetSource(IConnectionSettings? settings, IContributionCatalog catalog) =>
        settings is null ? "No connection" : DatabaseAnalysisAdapter.GetLabel(catalog, settings.ContributionId);
}
