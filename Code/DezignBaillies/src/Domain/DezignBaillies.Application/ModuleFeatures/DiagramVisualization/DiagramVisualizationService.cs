using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.ModuleFeatures.DiagramVisualization;

namespace DezignBaillies.Application.ModuleFeatures.DiagramVisualization;

public class DiagramVisualizationService : IDiagramVisualizationService
{
    private IFeatureCatalog _catalog;

    public DiagramVisualizationService(IFeatureCatalog catalog)
    {
        _catalog = catalog;
    }

    public async Task<object?> GetViewerAsync(string contributionId, string diagram, InterfaceTypeEnum interfaceType)
    {
        if (!_catalog.DiagramViewers.TryGetValue(contributionId, out var entry))
            return null;

        if (!entry.ContributionInfo.SupportedInterfaceTypes.Contains(interfaceType))
            return null;

        return await entry.Instance.GetViewerAsync(diagram, interfaceType);
    }
}
