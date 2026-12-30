using DezignBaillies.Contracts.Structure;

namespace PersistenceSqlite.Dtos;

public class StructureReadingDto
{
    public int Id { get; set; }
    public int DatabaseId { get; set; }
    public StructureKindEnum Kind { get; set; }
    public ReadingStateEnum State { get; set; }
    public string? Reason { get; set; }
}
