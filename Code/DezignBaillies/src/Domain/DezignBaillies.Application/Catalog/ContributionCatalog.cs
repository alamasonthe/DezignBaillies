using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Application.Catalog;

public class ContributionCatalog : IContributionCatalog
{
    public IList<IModule> Modules { get; set; } = [];

    public IDictionary<string, IContributionCatalogEntry<IDatabaseAnalysis>> DatabaseAnalyses { get; set; }
        = new Dictionary<string, IContributionCatalogEntry<IDatabaseAnalysis>>();

    public IDictionary<string, IContributionCatalogEntry<IDiagramGeneration>> DiagramGenerators { get; set; }
        = new Dictionary<string, IContributionCatalogEntry<IDiagramGeneration>>();

    public IDictionary<string, IContributionCatalogEntry<IDiagramVisualization>> DiagramViewers { get; set; }
        = new Dictionary<string, IContributionCatalogEntry<IDiagramVisualization>>();

    public IDictionary<string, IContributionCatalogEntry<ISqlSyntax>> SqlSyntaxes { get; set; }
        = new Dictionary<string, IContributionCatalogEntry<ISqlSyntax>>();

    public IDictionary<string, IContributionCatalogEntry<ISqlExecution>> SqlExecutions { get; set; }
        = new Dictionary<string, IContributionCatalogEntry<ISqlExecution>>();
}
