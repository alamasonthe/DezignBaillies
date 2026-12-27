using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Contracts.ModuleFeatures.DiagramVisualization;

public interface IDiagramVisualizationService
{
    Task<object?> GetViewerAsync(string moduleName, string format, string diagram, InterfaceTypeEnum interfaceType);
}
