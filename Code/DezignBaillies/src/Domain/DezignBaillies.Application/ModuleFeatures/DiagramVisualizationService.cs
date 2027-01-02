using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.ModuleFeatures;

namespace DezignBaillies.Application.ModuleFeatures;

public class DiagramVisualizationService : IDiagramVisualizationService
{
    private IContributionCatalog _catalog;

    public DiagramVisualizationService(IContributionCatalog catalog)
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
