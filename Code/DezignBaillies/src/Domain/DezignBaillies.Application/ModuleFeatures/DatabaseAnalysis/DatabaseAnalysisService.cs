using DezignBaillies.Application.Databases;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures.DatabaseAnalysis;

namespace DezignBaillies.Application.ModuleFeatures.DatabaseAnalysis;

public class DatabaseAnalysisService : IDatabaseAnalysisService
{
    private IFeatureCatalog _catalog;

    public DatabaseAnalysisService(IFeatureCatalog catalog)
    {
        _catalog = catalog;
    }

    public IConnectionSettings CreateConnectionSettings(string contributionId)
    {
        return new ConnectionSettings
        {
            ContributionId = contributionId,
            ConnectionSettingsJson = GetAnalysis(contributionId).CreateConnectionSettings()
        };
    }

    public async Task<(bool Success, string? ErrorMessage)> TryConnectionAsync(IConnectionSettings settings)
    {
        var analysis = FindAnalysis(settings.ContributionId);
        if (analysis is null)
            return (false, $"Database analysis '{settings.ContributionId}' is unavailable.");

        return await analysis.TryConnectionAsync(settings.ConnectionSettingsJson);
    }

    public IConnectionPage? GetConnectionPage(IConnectionSettings settings)
    {
        return FindAnalysis(settings.ContributionId)
            ?.GetConnectionPage(settings.ConnectionSettingsJson);
    }

    public string ProposeName(IConnectionSettings settings)
    {
        return GetAnalysis(settings.ContributionId).ProposeName(settings.ConnectionSettingsJson);
    }

    public Task<IDatabaseStructure> ExtractStructureAsync(IConnectionSettings settings)
    {
        return GetAnalysis(settings.ContributionId).ExtractStructureAsync(settings.ConnectionSettingsJson);
    }

    private IDatabaseAnalysis GetAnalysis(string contributionId)
    {
        return FindAnalysis(contributionId)
            ?? throw new InvalidOperationException($"Database analysis '{contributionId}' is unavailable.");
    }

    private IDatabaseAnalysis? FindAnalysis(string contributionId)
    {
        return _catalog.DatabaseAnalyses.TryGetValue(contributionId, out var entry) ? entry.Instance : null;
    }
}
