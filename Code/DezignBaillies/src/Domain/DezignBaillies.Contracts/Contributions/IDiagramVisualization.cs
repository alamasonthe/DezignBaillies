namespace DezignBaillies.Contracts.Contributions;

public interface IDiagramVisualization : IContributionSettings
{
    Task<object?> GetViewerAsync(string diagram, InterfaceTypeEnum interfaceType);
}
