using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures.SqlSyntax;

namespace DezignBaillies.Application.ModuleFeatures.SqlSyntax;

public class SqlSyntaxService : ISqlSyntaxService
{
    private IFeatureCatalog _catalog;

    public SqlSyntaxService(IFeatureCatalog catalog)
    {
        _catalog = catalog;
    }

    public ISqlSyntax? GetSyntax(IDatabase database)
    {
        // The settings are missing when they were saved with another Windows account.
        if (database.ConnectionSettings is not { } settings
            || !_catalog.DatabaseAnalyses.TryGetValue(settings.ContributionId, out var analysis)
            || analysis.ContributionInfo.Dialect is not { } dialect)
            return null;

        // The first one is used, as for the diagram viewers.
        return _catalog.SqlSyntaxes.Values
            .Where(entry => entry.ContributionInfo.Dialect == dialect)
            .OrderBy(entry => entry.ContributionInfo.Label, StringComparer.Ordinal)
            .FirstOrDefault()
            ?.Instance;
    }
}
