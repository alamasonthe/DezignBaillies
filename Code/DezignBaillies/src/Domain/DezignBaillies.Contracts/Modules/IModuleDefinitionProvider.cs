namespace DezignBaillies.Contracts.Modules;

public interface IModuleDefinitionProvider
{
    IModuleDefinition? GetDefinition(ModuleTypeEnum type);
}
