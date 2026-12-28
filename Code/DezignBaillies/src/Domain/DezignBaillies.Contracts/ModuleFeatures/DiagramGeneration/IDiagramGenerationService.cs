using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Contracts.ModuleFeatures.DiagramGeneration;

public interface IDiagramGenerationService
{
    /// <summary>Generates a diagram with the settings of its format.</summary>
    Task<string> GenerateDiagramAsync(string contributionId, IDatabaseStructure structure, IDiagramOptions options);
}
