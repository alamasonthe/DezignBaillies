using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Contracts.Contributions;

public interface IDiagramGeneration : IContributionSettings
{
    /// <param name="settingsJson">Settings of the diagram format. A missing value means the default of the generator.</param>
    Task<string> GenerateDiagramAsync(IDatabaseStructure structure, IDiagramOptions options, string settingsJson);
}
