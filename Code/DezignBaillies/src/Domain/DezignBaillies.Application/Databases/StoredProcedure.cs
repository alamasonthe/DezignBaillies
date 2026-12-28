using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class StoredProcedure : IStoredProcedure
{
    public required string SchemaName { get; set; }
    public required string Name { get; set; }
    public IList<IProcedureParameter> Parameters { get; set; } = [];
    public string? Definition { get; set; }
    public IDependencies? Dependencies { get; set; }
    public string? DependenciesError { get; set; }
}
