using System.Reflection;
using System.Runtime.Loader;
using DezignBaillies.Contracts.Modules;

namespace ModuleProvider;

internal class AssemblyContextLoader(IEnumerable<string> assemblyPaths) : AssemblyLoadContext(isCollectible: true)
{
    private IList<AssemblyDependencyResolver> _resolvers = assemblyPaths
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .Select(path => new AssemblyDependencyResolver(path))
        .ToList();

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        var contracts = typeof(IModuleInfo).Assembly;
        if (AssemblyName.ReferenceMatchesDefinition(assemblyName, contracts.GetName()))
            return contracts;

        foreach (var resolver in _resolvers)
        {
            var path = resolver.ResolveAssemblyToPath(assemblyName);
            if (path != null)
                return LoadFromAssemblyPath(path);
        }
        return null;
    }

    protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
    {
        foreach (var resolver in _resolvers)
        {
            var path = resolver.ResolveUnmanagedDllToPath(unmanagedDllName);
            if (path != null)
                return LoadUnmanagedDllFromPath(path);
        }
        return IntPtr.Zero;
    }
}
