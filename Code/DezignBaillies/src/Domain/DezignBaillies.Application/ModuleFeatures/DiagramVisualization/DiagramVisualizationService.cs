using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.ModuleFeatures.DiagramVisualization;

namespace DezignBaillies.Application.ModuleFeatures.DiagramVisualization;

public class DiagramVisualizationService : IDiagramVisualizationService
{
    private IFeatureCatalog _catalog;

    public DiagramVisualizationService(IFeatureCatalog catalog)
    {
        _catalog = catalog;
    }

    public async Task<object?> GetViewerAsync(string contributionId, string diagram)
    {
        if (!_catalog.DiagramViewers.TryGetValue(contributionId, out var entry))
            return null;

        return await entry.Instance.GetViewerAsync(diagram);
    }
}
