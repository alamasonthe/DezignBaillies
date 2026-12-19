using DezignBaillies.Contracts.DbSchema;

namespace DezignBaillies.Contracts.Contributions.Type;

public interface IDiagramBuilder
{
    Task<string> BuildAsync(IDatabaseSchema schema);
}
