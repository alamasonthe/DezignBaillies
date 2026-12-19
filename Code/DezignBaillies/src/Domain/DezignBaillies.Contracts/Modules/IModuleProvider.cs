namespace DezignBaillies.Contracts.Modules;

public interface IModuleProvider
{
    Task<IList<IModuleSource>> GetModulesAsync(IList<string> errors);
    Task SaveModuleInfoAsync(IModuleInfo module, string path);
}
