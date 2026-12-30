namespace DezignBaillies.Contracts.Structure;

public interface IProcedureParameter
{
    public string Name { get; set; }
    public string DataType { get; set; }
    public ParameterDirectionEnum Direction { get; set; }
}
