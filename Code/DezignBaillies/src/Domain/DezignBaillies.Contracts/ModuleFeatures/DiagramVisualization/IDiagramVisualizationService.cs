using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Contracts.ModuleFeatures.DiagramVisualization;

public interface IDiagramVisualizationService
{
    Task<object?> GetViewerAsync(string contributionId, string diagram, InterfaceTypeEnum interfaceType);
}
