using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Contracts.Contributions;

public interface IDatabaseAnalysis : IContributionSettings
{
    string CreateConnectionSettings();

    Task<(bool Success, string? ErrorMessage)> TryConnectionAsync(string connectionSettingsJson);

    IConnectionPage? GetConnectionPage(string connectionSettingsJson);

    Task<IDatabaseStructure> ExtractStructureAsync(string connectionSettingsJson);
}
