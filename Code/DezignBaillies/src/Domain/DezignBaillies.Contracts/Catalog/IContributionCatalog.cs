using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Contracts.Catalog;

// Each dictionary of contributions uses the contribution identifier as its key.
public interface IContributionCatalog
{
    /// <summary>All the modules that were found, even the ones that are not loaded.</summary>
    IList<IModule> Modules { get; set; }

    IDictionary<string, IContributionCatalogEntry<IDatabaseAnalysis>> DatabaseAnalyses { get; set; }
    IDictionary<string, IContributionCatalogEntry<IDiagramGeneration>> DiagramGenerators { get; set; }
    IDictionary<string, IContributionCatalogEntry<IDiagramVisualization>> DiagramViewers { get; set; }
    IDictionary<string, IContributionCatalogEntry<ISqlSyntax>> SqlSyntaxes { get; set; }
    IDictionary<string, IContributionCatalogEntry<ISqlExecution>> SqlExecutions { get; set; }
}
