using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Contracts.Catalog;

// Each dictionary uses the contribution identifier as its key.
public interface IFeatureCatalog
{
    IDictionary<string, ICatalogEntry<IDatabaseAnalysis>> DatabaseAnalyses { get; set; }
    IDictionary<string, ICatalogEntry<IDiagramGeneration>> DiagramGenerators { get; set; }
    IDictionary<string, ICatalogEntry<IDiagramVisualization>> DiagramViewers { get; set; }
    IDictionary<string, ICatalogEntry<ISqlSyntax>> SqlSyntaxes { get; set; }
    IDictionary<string, ICatalogEntry<ISqlExecution>> SqlExecutions { get; set; }
}
