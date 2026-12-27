using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Contracts.ModuleFeatures.DiagramGeneration;

public interface IDiagramGenerationService
{
    Task<string> GenerateDiagramAsync(string moduleName, IDatabaseStructure structure);
}
