using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Contracts.Contributions;

public interface IDatabaseAnalysis : IContributionSettings
{
    string CreateConnectionSettings();

    Task<(bool Success, string? ErrorMessage)> TryConnectionAsync(string connectionSettingsJson);

    IConnectionPage? GetConnectionPage(string connectionSettingsJson);

    /// <summary>Proposes a name for the database that these settings open.</summary>
    string ProposeName(string connectionSettingsJson);

    Task<IDatabaseStructure> ExtractStructureAsync(string connectionSettingsJson);
}
