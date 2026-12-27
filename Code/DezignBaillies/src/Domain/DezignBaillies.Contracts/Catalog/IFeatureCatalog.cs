using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Contracts.Catalog
{
    public interface IFeatureCatalog
    {
        IDictionary<string, ICatalogEntry<IDatabaseAnalysis>>
            DatabaseAnalyses
        { get; set; }

        IDictionary<string, ICatalogEntry<IDiagramGeneration>>
            DiagramGenerators
        { get; set; }

        IDictionary<string, IList<ICatalogEntry<IDiagramVisualization>>>
            DiagramViewers
        { get; set; }
    }
}
