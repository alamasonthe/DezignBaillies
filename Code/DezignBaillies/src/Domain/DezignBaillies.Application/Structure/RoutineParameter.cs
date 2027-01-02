using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class RoutineParameter : IRoutineParameter
{
    public required string Name { get; set; }
    public required string DataType { get; set; }
    public RoutineParameterModeEnum Mode { get; set; }
}
