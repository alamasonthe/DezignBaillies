using System.Reflection;
using System.Runtime.Loader;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Application.Modules;

internal class AssemblyContextLoader(string assemblyPath) : AssemblyLoadContext(isCollectible: true)
{
    private AssemblyDependencyResolver _resolver = new(assemblyPath);

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        var contracts = typeof(IModuleInfo).Assembly;
        if (AssemblyName.ReferenceMatchesDefinition(assemblyName, contracts.GetName()))
            return contracts;

        var path = _resolver.ResolveAssemblyToPath(assemblyName);
        return path == null ? null : LoadFromAssemblyPath(path);
    }

    protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
    {
        var path = _resolver.ResolveUnmanagedDllToPath(unmanagedDllName);
        return path == null ? IntPtr.Zero : LoadUnmanagedDllFromPath(path);
    }
}
