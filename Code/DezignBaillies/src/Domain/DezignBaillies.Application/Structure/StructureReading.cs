using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class StructureReading : IStructureReading
{
    public ReadingStateEnum State { get; set; }
    public string? Reason { get; set; }
}
