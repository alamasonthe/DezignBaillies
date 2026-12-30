using DezignBaillies.Contracts.Structure;

namespace PersistenceSqlite.Dtos;

public class SpecificKindDto
{
    public int Id { get; set; }
    public int DatabaseId { get; set; }
    public int Position { get; set; }
    public required string Name { get; set; }
    public required string PluralName { get; set; }
    public ReadingStateEnum State { get; set; }
    public string? Reason { get; set; }
    public IList<SpecificObjectDto> Objects { get; set; } = [];
}
