using System.Reflection;
using System.Runtime.Loader;
using DezignBaillies.Contracts.Modules;

namespace ModuleProvider;

// Isolates the assemblies of one module. Contracts stays shared with the application.
// Modules stay loaded until the application closes: a collectible context would be unloaded by the garbage collector.
internal class AssemblyContextLoader : AssemblyLoadContext
{
    private IDictionary<string, AssemblyDependencyResolver> _resolvers
        = new Dictionary<string, AssemblyDependencyResolver>(StringComparer.OrdinalIgnoreCase);

    internal Assembly LoadModuleAssembly(string path)
    {
        if (!_resolvers.ContainsKey(path))
            _resolvers.Add(path, new AssemblyDependencyResolver(path));

        return LoadFromAssemblyPath(path);
    }

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        var contracts = typeof(IModuleInfo).Assembly;
        if (AssemblyName.ReferenceMatchesDefinition(assemblyName, contracts.GetName()))
            return contracts;

        foreach (var resolver in _resolvers.Values)
        {
            var path = resolver.ResolveAssemblyToPath(assemblyName);
            if (path != null)
                return LoadFromAssemblyPath(path);
        }

        return null;
    }

    protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
    {
        foreach (var resolver in _resolvers.Values)
        {
            var path = resolver.ResolveUnmanagedDllToPath(unmanagedDllName);
            if (path != null)
                return LoadUnmanagedDllFromPath(path);
        }

        return IntPtr.Zero;
    }
}
