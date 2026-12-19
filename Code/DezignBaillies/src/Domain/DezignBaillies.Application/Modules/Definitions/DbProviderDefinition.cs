using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Application.Modules.Definitions;

public class DbProviderDefinition : IModuleDefinition
{
    public ModuleTypeEnum Type { get; set; } = ModuleTypeEnum.DbProvider;
    public IList<IContributionRequirement> Requirements { get; set; } =
    [
        new ContributionRequirement
        {
            Type = ContributionTypeEnum.DatabaseSchemaExtractor,
            Minimum = 1,
            Maximum = 1
        },
        new ContributionRequirement
        {
            Type = ContributionTypeEnum.ConnectionPage,
            Minimum = 1,
            Maximum = 1
        }
    ];
}
