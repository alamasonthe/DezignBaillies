using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Contracts.Contributions;

public interface IDiagramGeneration : IContributionSettings
{
    Task<string> GenerateDiagramAsync(IDatabaseStructure structure);
}
