using DezignBaillies.Contracts.Structure;

namespace PersistenceSqlite.Dtos;

/// <summary>Saved as JSON in a column of its database.</summary>
public class UnreadStructurePartDto
{
    public StructureKindEnum Part { get; set; }
    public ReadingStateEnum State { get; set; }
    public string? Reason { get; set; }
}
