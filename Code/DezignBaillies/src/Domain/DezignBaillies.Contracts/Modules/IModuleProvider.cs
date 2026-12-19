namespace DezignBaillies.Contracts.Modules;

public interface IModuleProvider
{
    Task<IList<IModuleSource>> GetModulesAsync();
}
