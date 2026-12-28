using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class View : IView
{
    public required string SchemaName { get; set; }
    public required string Name { get; set; }
    public IList<IColumn> Columns { get; set; } = [];
    public string? Definition { get; set; }
    public IDependencies? Dependencies { get; set; }
    public string? DependenciesError { get; set; }
}
