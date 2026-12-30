using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Dtos;

namespace DezignBaillies.Adapters;

/// <summary>Converts the types of databases that the modules can analyze.</summary>
public static class DatabaseAnalysisAdapter
{
    public static IList<DatabaseAnalysisDto> GetDatabaseAnalyses(IFeatureCatalog catalog)
    {
        return catalog.DatabaseAnalyses.Values
            .Select(entry => new DatabaseAnalysisDto
            {
                ContributionId = entry.ContributionInfo.Id,
                Label = entry.ContributionInfo.Label,
                ModuleName = entry.ModuleInfo.Name
            })
            .OrderBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Returns the name of a type of database, or its id when its module is missing.</summary>
    public static string GetLabel(IFeatureCatalog catalog, string contributionId) =>
        catalog.DatabaseAnalyses.TryGetValue(contributionId, out var entry) ? entry.ContributionInfo.Label : contributionId;
}
