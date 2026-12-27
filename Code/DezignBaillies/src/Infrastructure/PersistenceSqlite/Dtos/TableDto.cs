namespace PersistenceSqlite.Dtos;

public class TableDto
{
    public int Id { get; set; }
    public int SchemaId { get; set; }
    public int Position { get; set; }
    public required string Name { get; set; }
    public string? PrimaryKeyName { get; set; }
    public IList<ColumnDto> Columns { get; set; } = [];
    public IList<ForeignKeyDto> ForeignKeys { get; set; } = [];
}
