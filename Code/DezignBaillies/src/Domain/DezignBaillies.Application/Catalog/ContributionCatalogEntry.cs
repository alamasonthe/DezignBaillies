using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Application.Catalog;

public class ContributionCatalogEntry<T> : IContributionCatalogEntry<T>
{
    public required IModule Module { get; set; }
    public required IContribution Contribution { get; set; }
    public required T Instance { get; set; }
}
