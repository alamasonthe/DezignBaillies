using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Contracts.ModuleFeatures;

public interface IDatabaseAnalysisService
{
    IConnectionSettings CreateConnectionSettings(string contributionId);
    Task<(bool Success, string? ErrorMessage)> TryConnectionAsync(IConnectionSettings settings);
    IConnectionPage? GetConnectionPage(IConnectionSettings settings, IDatabaseNaming naming);
    Task<IDatabaseStructure> ExtractStructureAsync(IConnectionSettings settings);
}
