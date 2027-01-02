namespace PersistenceSqlite.Dtos;

public class SpecificDatabaseObjectDto
{
    public int Id { get; set; }
    public int SpecificDatabaseObjectReadingId { get; set; }

    // The table or the view that contains the object. Both are empty for an object of the database itself.
    public int? TableId { get; set; }
    public TableDto? Table { get; set; }
    public int? ViewId { get; set; }
    public ViewDto? View { get; set; }
    public int Position { get; set; }
    public string? SchemaName { get; set; }
    public required string Name { get; set; }

    // The properties are always read together, so they do not need their own table.
    public List<SpecificDatabaseObjectPropertyDto> Properties { get; set; } = [];
    public string? Definition { get; set; }
    public bool IsDefinitionReadable { get; set; }
}
