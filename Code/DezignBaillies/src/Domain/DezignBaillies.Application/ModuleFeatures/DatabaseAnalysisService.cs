using DezignBaillies.Application.Databases;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.ModuleFeatures;

public class DatabaseAnalysisService : IDatabaseAnalysisService
{
    private IContributionCatalog _catalog;

    public DatabaseAnalysisService(IContributionCatalog catalog)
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

        return await analysis.TryConnectionAsync(GetJson(settings));
    }

    public IConnectionPage? GetConnectionPage(IConnectionSettings settings, IDatabaseNaming naming)
    {
        return FindAnalysis(settings.ContributionId)
            ?.GetConnectionPage(GetJson(settings), naming);
    }

    public Task<IDatabaseStructure> GetStructureAsync(IConnectionSettings settings)
    {
        return GetAnalysis(settings.ContributionId).GetStructureAsync(GetJson(settings));
    }

    private static string GetJson(IConnectionSettings settings)
    {
        return settings.ConnectionSettingsJson
            ?? throw new InvalidOperationException("The connection settings cannot be read with this Windows account.");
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
