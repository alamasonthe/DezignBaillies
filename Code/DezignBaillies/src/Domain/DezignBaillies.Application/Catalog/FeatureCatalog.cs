using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Application.Catalog;

public class FeatureCatalog : IFeatureCatalog
{
    public IDictionary<string, ICatalogEntry<IDatabaseAnalysis>> DatabaseAnalyses { get; set; }
        = new Dictionary<string, ICatalogEntry<IDatabaseAnalysis>>();

    public IDictionary<string, ICatalogEntry<IDiagramGeneration>> DiagramGenerators { get; set; }
        = new Dictionary<string, ICatalogEntry<IDiagramGeneration>>();

    public IDictionary<string, IList<ICatalogEntry<IDiagramVisualization>>> DiagramViewers { get; set; }
        = new Dictionary<string, IList<ICatalogEntry<IDiagramVisualization>>>();
}
