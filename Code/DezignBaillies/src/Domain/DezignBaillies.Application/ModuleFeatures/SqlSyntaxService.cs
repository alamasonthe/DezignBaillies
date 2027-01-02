using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures;

namespace DezignBaillies.Application.ModuleFeatures;

public class SqlSyntaxService : ISqlSyntaxService
{
    private IContributionCatalog _catalog;

    public SqlSyntaxService(IContributionCatalog catalog)
    {
        _catalog = catalog;
    }

    public ISqlSyntax? GetSyntax(IDatabase database)
    {
        // The settings are missing when they were saved with another Windows account.
        if (database.ConnectionSettings is not { } settings
            || !_catalog.DatabaseAnalyses.TryGetValue(settings.ContributionId, out var analysis)
            || analysis.Contribution.SqlDialect is not { } dialect)
            return null;

        // The first one is used, as for the diagram viewers.
        return _catalog.SqlSyntaxes.Values
            .Where(entry => entry.Contribution.SqlDialect == dialect)
            .OrderBy(entry => entry.Contribution.Label, StringComparer.Ordinal)
            .FirstOrDefault()
            ?.Instance;
    }
}
