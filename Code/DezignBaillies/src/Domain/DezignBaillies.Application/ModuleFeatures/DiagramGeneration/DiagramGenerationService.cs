using DezignBaillies.Contracts.Catalog;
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

    public Task<string> GenerateDiagramAsync(string contributionId, IDatabaseStructure structure)
    {
        if (!_catalog.DiagramGenerators.TryGetValue(contributionId, out var entry))
            throw new InvalidOperationException($"Diagram generator '{contributionId}' is unavailable.");

        return entry.Instance.GenerateDiagramAsync(structure);
    }
}
