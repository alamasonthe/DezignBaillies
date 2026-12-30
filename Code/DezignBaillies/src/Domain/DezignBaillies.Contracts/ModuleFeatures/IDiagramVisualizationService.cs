
namespace DezignBaillies.Contracts.ModuleFeatures;

public interface IDiagramVisualizationService
{
    Task<object?> GetViewerAsync(string contributionId, string diagram);
}
