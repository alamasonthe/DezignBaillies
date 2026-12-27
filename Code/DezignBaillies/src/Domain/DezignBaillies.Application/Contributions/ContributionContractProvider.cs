using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.ModuleFeatures.DatabaseAnalysis;
using DezignBaillies.Contracts.ModuleFeatures.DiagramGeneration;
using DezignBaillies.Contracts.ModuleFeatures.DiagramVisualization;
using DezignBaillies.Contracts.ModuleFeatures.Shared;

namespace DezignBaillies.Application.Contributions;

public class ContributionContractProvider
{
    private Dictionary<ContributionTypeEnum, Type> _contracts = new()
    {
        /*
        [ContributionTypeEnum.DatabaseSchemaExtractor] = typeof(IDatabaseSchemaExtractor),
        [ContributionTypeEnum.ConnectionPage] = typeof(IConnectionPage),
        [ContributionTypeEnum.DiagramBuilder] = typeof(IDiagramBuilder),
        [ContributionTypeEnum.ViewerPage] = typeof(IViewerPage),
        [ContributionTypeEnum.SettingsPage] = typeof(ISettingsPage)
        */
    };

    public Type? GetContract(ContributionTypeEnum type) => _contracts.GetValueOrDefault(type);
}
