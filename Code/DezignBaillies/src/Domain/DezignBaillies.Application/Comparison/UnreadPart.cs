using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Comparison;

public class UnreadPart : IUnreadPart
{
    public StructureKindEnum Part { get; set; }
    public string? SpecificDatabaseObjectType { get; set; }
    public string? SpecificDatabaseObjectTypePluralName { get; set; }
    public ReadingStateEnum ReferenceState { get; set; }
    public string? ReferenceReason { get; set; }
    public ReadingStateEnum ComparedState { get; set; }
    public string? ComparedReason { get; set; }
    public bool IsReferenceOutdated { get; set; }
    public bool IsComparedOutdated { get; set; }
}
