using DezignBaillies.Contracts.DbSchema;

namespace DezignBaillies.Contracts.Contributions.Type;

public interface IDiagramBuilder : IContribution
{
    Task<string> BuildAsync(IDatabaseSchema schema);
}
