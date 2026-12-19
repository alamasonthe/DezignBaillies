using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Application.Modules;

public class ModuleDefinitionProvider(IEnumerable<IModuleDefinition> definitions) : IModuleDefinitionProvider
{
    private IList<IModuleDefinition> _definitions = definitions.ToList();

    public IModuleDefinition? GetDefinition(ModuleTypeEnum type)
    {
        return _definitions.SingleOrDefault(definition => definition.Type == type);
    }
}
