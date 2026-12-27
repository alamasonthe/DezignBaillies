using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.ModuleFeatures.DatabaseAnalysis;

namespace DezignBaillies.Adapters;

public class ConnectionsAdapter(IFeatureCatalog catalog, IDatabaseAnalysisService databaseAnalysis)
{
    public IList<DatabaseAnalysisItemAdapter> GetDatabaseAnalyses()
    {
        return catalog.DatabaseAnalyses.Values
            .Where(entry => entry.ContributionInfo.SupportedInterfaceTypes.Contains(InterfaceTypeEnum.Wpf))
            .Select(entry => new DatabaseAnalysisItemAdapter
            {
                ContributionId = entry.ContributionInfo.Id,
                Label = entry.ContributionInfo.Label,
                ModuleName = entry.ModuleInfo.Name
            })
            .OrderBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public object? CreateConnectionPage(string contributionId)
    {
        var settings = databaseAnalysis.CreateConnectionSettings(contributionId);
        return databaseAnalysis.GetConnectionPage(settings, InterfaceTypeEnum.Wpf);
    }
}
