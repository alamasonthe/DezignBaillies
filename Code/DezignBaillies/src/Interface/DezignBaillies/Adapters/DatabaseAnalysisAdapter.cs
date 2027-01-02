using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Dtos;

namespace DezignBaillies.Adapters;

/// <summary>Converts the types of databases that the modules can analyze.</summary>
public static class DatabaseAnalysisAdapter
{
    public static IList<DatabaseAnalysisDto> GetDatabaseAnalyses(IContributionCatalog catalog)
    {
        return catalog.DatabaseAnalyses.Values
            .Select(entry => new DatabaseAnalysisDto
            {
                ContributionId = entry.Contribution.Id,
                Label = entry.Contribution.Label,
                ModuleName = entry.Module.Name
            })
            .OrderBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Returns the name of a type of database, or its id when its module is missing.</summary>
    public static string GetLabel(IContributionCatalog catalog, string contributionId) =>
        catalog.DatabaseAnalyses.TryGetValue(contributionId, out var entry) ? entry.Contribution.Label : contributionId;
}
