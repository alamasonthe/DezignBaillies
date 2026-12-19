using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Contributions.Type;

namespace DezignBaillies.Application.Modules;

public class ContributionContractProvider
{
    private Dictionary<ContributionTypeEnum, Type> _contracts = new()
    {
        [ContributionTypeEnum.DatabaseSchemaExtractor] = typeof(IDatabaseSchemaExtractor),
        [ContributionTypeEnum.ConnectionPage] = typeof(IConnectionPage),
        [ContributionTypeEnum.DiagramBuilder] = typeof(IDiagramBuilder),
        [ContributionTypeEnum.ViewerPage] = typeof(IViewerPage),
        [ContributionTypeEnum.SettingsPage] = typeof(ISettingsPage)
    };

    public Type? GetContract(ContributionTypeEnum type) => _contracts.GetValueOrDefault(type);
}
