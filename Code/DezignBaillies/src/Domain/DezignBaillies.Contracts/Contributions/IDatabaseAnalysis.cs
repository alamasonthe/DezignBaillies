using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Contracts.Contributions;

public interface IDatabaseAnalysis : IContributionSettings
{
    string CreateConnectionSettings();

    Task<(bool Success, string? ErrorMessage)> TryConnectionAsync(string connectionSettingsJson);

    IConnectionPage? GetConnectionPage(string connectionSettingsJson, IDatabaseNaming naming);

    Task<IDatabaseStructure> ExtractStructureAsync(string connectionSettingsJson);
}
