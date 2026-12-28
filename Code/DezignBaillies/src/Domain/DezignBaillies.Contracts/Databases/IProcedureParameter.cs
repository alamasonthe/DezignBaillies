namespace DezignBaillies.Contracts.Databases;

public interface IProcedureParameter
{
    public string Name { get; set; }
    public string DataType { get; set; }
    public ParameterDirectionEnum Direction { get; set; }
}
