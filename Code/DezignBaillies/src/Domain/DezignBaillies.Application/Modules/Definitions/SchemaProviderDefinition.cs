using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Application.Modules.Definitions;

public class SchemaProviderDefinition : IModuleDefinition
{
    public ModuleTypeEnum Type { get; set; } = ModuleTypeEnum.SchemaProvider;
    public IList<IContributionRequirement> Requirements { get; set; } =
    [
        new ContributionRequirement
        {
            Type = ContributionTypeEnum.DiagramBuilder,
            Minimum = 1,
            Maximum = 1
        },
        new ContributionRequirement
        {
            Type = ContributionTypeEnum.ViewerPage,
            Minimum = 1,
            Maximum = null
        }
    ];
}
