namespace DezignBaillies.Contracts.Modules;

public interface IModuleProvider
{
    Task<IList<IModuleLoadResult>> LoadModulesAsync();
}
