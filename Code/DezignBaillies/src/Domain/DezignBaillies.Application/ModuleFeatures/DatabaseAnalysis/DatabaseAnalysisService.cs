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
        var analysis = FindAnalysis(contributionId)
            ?? throw new InvalidOperationException($"Database analysis '{contributionId}' is unavailable.");

        return new ConnectionSettings
        {
            ContributionId = contributionId,
            ConnectionSettingsJson = analysis.CreateConnectionSettings()
        };
    }

    public async Task<(bool Success, string? ErrorMessage)> TryConnectionAsync(IConnectionSettings settings)
    {
        var analysis = FindAnalysis(settings.ContributionId);
        if (analysis is null)
            return (false, $"Database analysis '{settings.ContributionId}' is unavailable.");

        return await analysis.TryConnectionAsync(settings.ConnectionSettingsJson);
    }

    public IConnectionPage? GetConnectionPage(IConnectionSettings settings, InterfaceTypeEnum interfaceType)
    {
        return FindAnalysis(settings.ContributionId)
            ?.GetConnectionPage(interfaceType, settings.ConnectionSettingsJson);
    }

    public Task<IDatabaseStructure> ExtractStructureAsync(IConnectionSettings settings)
    {
        var analysis = FindAnalysis(settings.ContributionId)
            ?? throw new InvalidOperationException($"Database analysis '{settings.ContributionId}' is unavailable.");

        return analysis.ExtractStructureAsync(settings.ConnectionSettingsJson);
    }

    private IDatabaseAnalysis? FindAnalysis(string contributionId)
    {
        return _catalog.DatabaseAnalyses.TryGetValue(contributionId, out var entry) ? entry.Instance : null;
    }
}
