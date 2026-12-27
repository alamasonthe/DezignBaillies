using DezignBaillies.Application.Contributions;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Application.Modules;

public class ModuleValidator(
    // ModuleDefinitionProvider definitions, 
    ContributionContractProvider contracts)
{
    public bool IsValid(IModule module)
    {
        /*
        if (module?.Info is null || module.Contributions is not { Count: > 0 })
            return false;

        var definition = definitions.GetDefinition(module.Type);
        if (definition is null)
            return false;

        foreach (var contribution in module.Contributions)
        {
            if (contribution?.Info is null)
                return false;

            var contract = contracts.GetContract(contribution.Type);
            var implementation = contribution.ImplementationType;
            if (contract is null || implementation is null || !implementation.IsVisible ||
                implementation.IsAbstract || implementation.ContainsGenericParameters ||
                !contract.IsAssignableFrom(implementation) || implementation.GetConstructors().Length == 0)
                return false;
        }

        foreach (var requirement in definition.Requirements)
        {
            var count = module.Contributions.Count(item => item.Type == requirement.Type);
            if (count < requirement.Minimum || count > requirement.Maximum)
                return false;
        }
        */
        return true;
    }
}
