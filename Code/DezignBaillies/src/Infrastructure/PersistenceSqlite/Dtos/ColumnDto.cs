namespace PersistenceSqlite.Dtos;

public class ColumnDto
{
    public int Id { get; set; }
    public int TableId { get; set; }
    public int Position { get; set; }
    public required string Name { get; set; }
    public required string DataType { get; set; }
    public bool IsNullable { get; set; }
    public string? DefaultExpression { get; set; }
    public bool IsComputed { get; set; }
    public string? ComputedExpression { get; set; }
    public bool IsAutoIncrement { get; set; }

    // Null when the column does not belong to the primary key.
    public int? PrimaryKeyPosition { get; set; }
    public List<SpecificDatabaseObjectPropertyDto> SpecificDatabaseObjectProperties { get; set; } = [];
}
