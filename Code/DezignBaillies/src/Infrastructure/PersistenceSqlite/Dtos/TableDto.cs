namespace PersistenceSqlite.Dtos;

public class TableDto
{
    public int Id { get; set; }
    public int DatabaseId { get; set; }
    public int Position { get; set; }
    public string? SchemaName { get; set; }
    public required string Name { get; set; }
    public string? PrimaryKeyName { get; set; }
    public bool? IsPrimaryKeyNameGenerated { get; set; }
    public IList<ColumnDto> Columns { get; set; } = [];
    public IList<ForeignKeyDto> ForeignKeys { get; set; } = [];
    public IList<IndexDto> Indexes { get; set; } = [];
    public IList<UniqueConstraintDto> UniqueConstraints { get; set; } = [];
    public IList<CheckConstraintDto> CheckConstraints { get; set; } = [];
    public IList<TriggerDto> Triggers { get; set; } = [];
    public string? CreatedFor { get; set; }
    public List<SpecificPropertyDto> PrimaryKeyProperties { get; set; } = [];
    public List<SpecificPropertyDto> SpecificProperties { get; set; } = [];
}
