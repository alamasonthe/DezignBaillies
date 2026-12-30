using DezignBaillies.Adapters;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures.DatabaseAnalysis;
using DezignBaillies.Dtos;

namespace DezignBaillies.Services;

public class ConnectionsService(IFeatureCatalog catalog, IDatabaseAnalysisService databaseAnalysis)
{
    public IList<DatabaseAnalysisDto> GetDatabaseAnalyses() => DatabaseAnalysisAdapter.GetDatabaseAnalyses(catalog);

    public IConnectionSettings CreateConnectionSettings(string contributionId)
    {
        return databaseAnalysis.CreateConnectionSettings(contributionId);
    }

    /// <summary>Returns a copy of the settings of a database, or new ones when this Windows account cannot read them.</summary>
    public IConnectionSettings GetConnectionSettings(IDatabase database)
    {
        var saved = database.ConnectionSettings ?? throw new InvalidOperationException("The database has no connection.");
        var settings = databaseAnalysis.CreateConnectionSettings(saved.ContributionId);
        settings.ConnectionSettingsJson = saved.ConnectionSettingsJson ?? settings.ConnectionSettingsJson;
        return settings;
    }

    /// <summary>Returns the name of a type of database.</summary>
    public string GetLabel(string contributionId) => DatabaseAnalysisAdapter.GetLabel(catalog, contributionId);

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
