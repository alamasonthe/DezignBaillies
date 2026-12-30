using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class ProcedureParameter : IProcedureParameter
{
    public required string Name { get; set; }
    public required string DataType { get; set; }
    public ParameterDirectionEnum Direction { get; set; }
}
