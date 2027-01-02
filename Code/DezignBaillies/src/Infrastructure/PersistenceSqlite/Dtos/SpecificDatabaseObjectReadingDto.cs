using DezignBaillies.Contracts.Structure;

namespace PersistenceSqlite.Dtos;

public class SpecificDatabaseObjectReadingDto
{
    public int Id { get; set; }
    public int DatabaseId { get; set; }
    public int Position { get; set; }
    public required string SpecificDatabaseObjectType { get; set; }
    public required string SpecificDatabaseObjectTypePluralName { get; set; }
    public ReadingStateEnum State { get; set; }
    public string? Reason { get; set; }

    // The objects of this type.
    public IList<SpecificDatabaseObjectDto> SpecificDatabaseObjects { get; set; } = [];
}
