using DezignBaillies.Application.Modules;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions.Type;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Application.Catalog;

public class CatalogService(IModuleService modules) : ICatalogService
{
    public async Task<IModuleCatalog> BuildAsync(string root)
    {
        var catalog = new ModuleCatalog();
        foreach (var path in modules.GetModuleInfoPaths(root))
        {
            try
            {
                var module = await modules.LoadModuleInfoAsync(path);
                LoadContributions(module, catalog);
                catalog.Modules.Add(module);
            }
            catch (Exception error)
            {
                catalog.Errors.Add($"{path}: {error.Message}");
            }
        }
        return catalog;
    }

    private static void LoadContributions(IModuleInfo module, ModuleCatalog catalog)
    {
        var directory = Path.GetDirectoryName(module.FilePath)!;
        Type[] contracts = module.Type switch
        {
            ModuleTypeEnum.DbProvider => [typeof(IDatabaseSchemaExtractor), typeof(IConnectionPage)],
            ModuleTypeEnum.SchemaProvider => [typeof(IDiagramBuilder), typeof(IViewerPage)],
            _ => throw new InvalidDataException("Unknown module type.")
        };

        AssemblyContextLoader? context = null;
        var count = catalog.Entries.Count;
        foreach (var item in module.Contributions.Where(item => item.Active))
        {
            try
            {
                var contract = contracts.SingleOrDefault(type => type.Name == item.InterfaceType)
                    ?? throw new InvalidDataException($"Unsupported contract '{item.InterfaceType}'.");
                var mainPath = AssemblyPath(directory, module.Assembly);
                var path = item.Assembly == null ? mainPath : AssemblyPath(directory, item.Assembly);
                context ??= new AssemblyContextLoader(mainPath);
                var assembly = context.LoadFromAssemblyPath(path);
                var type = assembly.GetType(item.ClassName, throwOnError: true)!;
                if (!type.IsVisible || type.IsAbstract || type.ContainsGenericParameters ||
                    !contract.IsAssignableFrom(type) || type.GetConstructors().Length == 0)
                    throw new InvalidDataException($"Expected a public implementation of {contract.Name}.");

                catalog.Entries.Add(new CatalogEntry
                {
                    Module = module, Contribution = item, Contract = contract, Implementation = type
                });
            }
            catch (Exception error)
            {
                catalog.Errors.Add($"{module.FilePath} ({item.ClassName}): {error.Message}");
            }
        }
        if (catalog.Entries.Count == count)
            context?.Unload();
    }

    private static string AssemblyPath(string directory, string file)
    {
        if (string.IsNullOrWhiteSpace(file) || Path.GetFileName(file) != file ||
            !file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Invalid module assembly name '{file}'.");

        var path = Path.Combine(directory, file);
        if (!File.Exists(path))
            throw new FileNotFoundException($"Module assembly '{file}' was not found.");
        return path;
    }
}
