using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.ModuleFeatures.DiagramVisualization;

namespace DezignBaillies.Application.ModuleFeatures.DiagramVisualization
{

    public class DiagramVisualizationService : IDiagramVisualizationService
    {
        private IFeatureCatalog _catalog;

        public DiagramVisualizationService(IFeatureCatalog catalog)
        {
            _catalog = catalog;
        }

        public async Task<object?> GetViewerAsync(
            string moduleName, string format, string diagram, InterfaceTypeEnum interfaceType)
        {
            var provider = GetProvider(moduleName, format, interfaceType);
            if (provider is null)
                return null;

            return await provider.GetViewerAsync(diagram, interfaceType);
        }

        private IDiagramVisualization? GetProvider(
            string moduleName, string format, InterfaceTypeEnum interfaceType)
        {
            if (!_catalog.DiagramViewers.TryGetValue(format, out var viewers))
                return null;

            return viewers.SingleOrDefault(entry =>
                entry.ModuleInfo.Name == moduleName &&
                entry.ContributionInfo.SupportedInterfaceTypes.Contains(interfaceType))
                ?.Instance;
        }
    }
}
