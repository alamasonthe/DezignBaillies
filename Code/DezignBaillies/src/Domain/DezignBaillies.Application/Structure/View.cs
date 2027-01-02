using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class View : IView
{
    public required string? SchemaName { get; set; }
    public required string Name { get; set; }
    public IList<IColumn> Columns { get; set; } = [];
    public IList<IIndex> Indexes { get; set; } = [];
    public IList<ITrigger> Triggers { get; set; } = [];
    public string? Definition { get; set; }
    public IDependencies? Dependencies { get; set; }
    public string? DependenciesError { get; set; }
}
