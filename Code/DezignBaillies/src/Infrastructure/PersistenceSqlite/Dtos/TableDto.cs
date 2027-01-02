namespace PersistenceSqlite.Dtos;

public class TableDto
{
    public int Id { get; set; }
    public int DatabaseId { get; set; }
    public int Position { get; set; }
    public string? SchemaName { get; set; }
    public required string Name { get; set; }
    public string? PrimaryKeyName { get; set; }

    // Only for the analyses of the previous versions. It is now a specific property.
    public bool? IsPrimaryKeyNameGenerated { get; set; }
    public IList<ColumnDto> Columns { get; set; } = [];
    public IList<ForeignKeyDto> ForeignKeys { get; set; } = [];
    public IList<IndexDto> Indexes { get; set; } = [];
    public IList<UniqueConstraintDto> UniqueConstraints { get; set; } = [];
    public IList<CheckConstraintDto> CheckConstraints { get; set; } = [];
    public IList<TriggerDto> Triggers { get; set; } = [];

    // Only for the analyses of the previous versions. It is now a specific property, whose value is encrypted, so a migration cannot write it.
    public string? PreviousCreatedFor { get; set; }
    public List<SpecificDatabaseObjectPropertyDto> PrimaryKeyProperties { get; set; } = [];
    public List<SpecificDatabaseObjectPropertyDto> SpecificDatabaseObjectProperties { get; set; } = [];
}
