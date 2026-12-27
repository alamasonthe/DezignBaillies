using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Contracts.ModuleFeatures.DatabaseAnalysis;

public interface IDatabaseAnalysisService
{
    IConnectionSettings CreateConnectionSettings(string contributionId);
    Task<(bool Success, string? ErrorMessage)> TryConnectionAsync(IConnectionSettings settings);
    object? GetConnectionPage(IConnectionSettings settings, InterfaceTypeEnum interfaceType);
    Task<IDatabaseStructure> ExtractStructureAsync(IConnectionSettings settings);
}
