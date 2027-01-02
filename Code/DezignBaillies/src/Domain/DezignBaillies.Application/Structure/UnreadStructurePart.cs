using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class UnreadStructurePart : IUnreadStructurePart
{
    public StructureKindEnum Part { get; set; }
    public ReadingStateEnum State { get; set; }
    public string? Reason { get; set; }
}
