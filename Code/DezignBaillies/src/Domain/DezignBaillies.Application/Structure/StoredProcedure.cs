using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class StoredProcedure : IStoredProcedure
{
    public required string? SchemaName { get; set; }
    public required string Name { get; set; }
    public IList<IProcedureParameter> Parameters { get; set; } = [];
    public string? Definition { get; set; }
    public IDependencies? Dependencies { get; set; }
    public string? DependenciesError { get; set; }
}
