using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures.DatabaseAnalysis;

namespace DezignBaillies.Adapters;

public class ConnectionsAdapter(IFeatureCatalog catalog, IDatabaseAnalysisService databaseAnalysis)
{
    public IList<DatabaseAnalysisItemAdapter> GetDatabaseAnalyses()
    {
        return catalog.DatabaseAnalyses.Values
            .Select(entry => new DatabaseAnalysisItemAdapter
            {
                ContributionId = entry.ContributionInfo.Id,
                Label = entry.ContributionInfo.Label,
                ModuleName = entry.ModuleInfo.Name
            })
            .OrderBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public IConnectionSettings CreateConnectionSettings(string contributionId)
    {
        return databaseAnalysis.CreateConnectionSettings(contributionId);
    }

    /// <summary>Lets the user name the database and complete the settings in the page of the module.</summary>
    /// <param name="showPage">Shows the page and returns true when the user connects, false when the user cancels.</param>
    /// <returns>The name of the database, or null when the user cancels.</returns>
    public string? Connect(IConnectionSettings settings, IDatabaseNaming naming, Func<IConnectionPage, bool> showPage)
    {
        var page = databaseAnalysis.GetConnectionPage(settings, naming)
            ?? throw new InvalidOperationException("The module does not provide a connection page.");

        if (!showPage(page))
            return null;

        settings.ConnectionSettingsJson = page.GetConnectionSettingsJson();
        return page.GetDatabaseName();
    }
}
