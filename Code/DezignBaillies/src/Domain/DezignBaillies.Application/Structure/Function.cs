using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class Function : IFunction
{
    public RoutineTypeEnum RoutineType { get; set; } = RoutineTypeEnum.Function;
    public string? SchemaName { get; set; }
    public required string Name { get; set; }
    public string? Definition { get; set; }
    public IDependencies? Dependencies { get; set; }
    public string? DependenciesError { get; set; }
}
