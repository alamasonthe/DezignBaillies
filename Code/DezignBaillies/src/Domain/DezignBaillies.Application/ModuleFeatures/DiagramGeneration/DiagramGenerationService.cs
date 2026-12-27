using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures.DiagramGeneration;

namespace DezignBaillies.Application.ModuleFeatures.DiagramGeneration;

public class DiagramGenerationService : IDiagramGenerationService
{
    private IFeatureCatalog _catalog;

    public DiagramGenerationService(IFeatureCatalog catalog)
    {
        _catalog = catalog;
    }

    public Task<string> GenerateDiagramAsync(string moduleName, IDatabaseStructure structure)
    {
        var provider = GetProvider(moduleName)
            ?? throw new InvalidOperationException($"Diagram generator '{moduleName}' is unavailable.");

        return provider.GenerateDiagramAsync(structure);
    }

    private IDiagramGeneration? GetProvider(string moduleName)
    {
        return _catalog.DiagramGenerators.Values
            .SingleOrDefault(entry => entry.ModuleInfo.Name == moduleName)
            ?.Instance;
    }
}
