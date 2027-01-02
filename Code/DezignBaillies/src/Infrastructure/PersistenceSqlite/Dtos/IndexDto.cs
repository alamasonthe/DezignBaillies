namespace PersistenceSqlite.Dtos;

public class IndexDto
{
    public int Id { get; set; }

    // An index belongs to a table or to a view.
    public int? TableId { get; set; }
    public int? ViewId { get; set; }
    public int Position { get; set; }
    public required string Name { get; set; }
    public bool IsUnique { get; set; }
    public bool IsFiltered { get; set; }
    public string? FilterExpression { get; set; }
    public string? Definition { get; set; }
    public IList<IndexColumnDto> Columns { get; set; } = [];
    public List<SpecificDatabaseObjectPropertyDto> SpecificDatabaseObjectProperties { get; set; } = [];
}
