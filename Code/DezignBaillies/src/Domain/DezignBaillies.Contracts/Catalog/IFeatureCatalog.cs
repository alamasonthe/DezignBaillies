using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Contracts.Catalog;

// Each dictionary uses the contribution identifier as its key.
public interface IFeatureCatalog
{
    IDictionary<string, IContributionCatalogEntry<IDatabaseAnalysis>> DatabaseAnalyses { get; set; }
    IDictionary<string, IContributionCatalogEntry<IDiagramGeneration>> DiagramGenerators { get; set; }
    IDictionary<string, IContributionCatalogEntry<IDiagramVisualization>> DiagramViewers { get; set; }
    IDictionary<string, IContributionCatalogEntry<ISqlSyntax>> SqlSyntaxes { get; set; }
    IDictionary<string, IContributionCatalogEntry<ISqlExecution>> SqlExecutions { get; set; }
}
