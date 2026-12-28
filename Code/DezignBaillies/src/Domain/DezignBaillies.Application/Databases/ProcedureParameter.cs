using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class ProcedureParameter : IProcedureParameter
{
    public required string Name { get; set; }
    public required string DataType { get; set; }
    public ParameterDirectionEnum Direction { get; set; }
}
