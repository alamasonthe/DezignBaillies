using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Comparison;

public class UnreadPart : IUnreadPart
{
    public StructureKindEnum Part { get; set; }
    public ISpecificKind? SpecificKind { get; set; }
    public required IStructureReading Reference { get; set; }
    public required IStructureReading Compared { get; set; }
    public bool IsReferenceOutdated { get; set; }
    public bool IsComparedOutdated { get; set; }
}
