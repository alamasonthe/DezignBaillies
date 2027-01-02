namespace DezignBaillies.Contracts.Structure;

public interface IRoutineParameter
{
    public string Name { get; set; }
    public string DataType { get; set; }
    public RoutineParameterModeEnum Mode { get; set; }
}
