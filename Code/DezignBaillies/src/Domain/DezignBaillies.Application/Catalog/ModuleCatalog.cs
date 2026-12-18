using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Application.Catalog;

public class ModuleCatalog : IModuleCatalog
{
    public IList<IModuleInfo> Modules { get; set; } = [];
    public IList<ICatalogEntry> Entries { get; set; } = [];
    public IList<string> Errors { get; set; } = [];

    public IList<ICatalogEntry> Filter<T>() where T : IContribution =>
        Entries.Where(entry => entry.Contract == typeof(T)).ToList();
}

public class CatalogEntry : ICatalogEntry
{
    public IModuleInfo Module { get; set; } = null!;
    public IContributionInfo Contribution { get; set; } = null!;
    public Type Contract { get; set; } = null!;
    public Type Implementation { get; set; } = null!;
}
