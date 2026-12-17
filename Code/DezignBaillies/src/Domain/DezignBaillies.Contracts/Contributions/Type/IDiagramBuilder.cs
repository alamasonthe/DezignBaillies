using DezignBaillies.Contracts.Interfaces;

namespace DezignBaillies.Contracts.Contributions.Type;

public interface IDiagramBuilder
{
    IContributionInfo Info { get; set; }
    Task<string> BuildAsync(IDatabaseSchema schema);
}
