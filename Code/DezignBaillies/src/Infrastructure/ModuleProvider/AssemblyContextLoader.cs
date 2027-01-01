using System.Reflection;
using System.Runtime.Loader;
using DezignBaillies.Contracts.Modules;

namespace ModuleProvider;

// Only Contracts and the approved process-wide libraries are shared with the application.
// Modules stay loaded until the application closes: a collectible context would be unloaded by the garbage collector.
internal class AssemblyContextLoader : AssemblyLoadContext
{
    private static HashSet<string> SharedLibraries { get; set; } = typeof(AssemblyContextLoader).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(attribute => attribute.Key == "SharedModuleLibraries").Value!
        .Split(';', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);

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

        // Resolve through the host even when an older installation still has a private copy.
        if (assemblyName.Name is { } name && SharedLibraries.Contains(name))
            return Default.LoadFromAssemblyName(assemblyName);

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
