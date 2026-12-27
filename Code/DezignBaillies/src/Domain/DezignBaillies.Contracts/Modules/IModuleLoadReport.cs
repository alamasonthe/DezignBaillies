namespace DezignBaillies.Contracts.Modules;

public interface IModuleLoadReport
{
    IList<IModuleLoadResult> Modules { get; set; }
}
