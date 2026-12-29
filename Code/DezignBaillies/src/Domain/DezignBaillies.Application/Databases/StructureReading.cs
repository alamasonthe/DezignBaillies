using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class StructureReading : IStructureReading
{
    public ReadingStateEnum State { get; set; }
    public string? Reason { get; set; }
}
