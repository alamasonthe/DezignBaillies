namespace PersistenceSqlite.Dtos;

public class ViewDto
{
    public int Id { get; set; }
    public int SchemaId { get; set; }
    public int Position { get; set; }
    public required string Name { get; set; }
    public string? Definition { get; set; }
    public IList<ViewColumnDto> Columns { get; set; } = [];
}
