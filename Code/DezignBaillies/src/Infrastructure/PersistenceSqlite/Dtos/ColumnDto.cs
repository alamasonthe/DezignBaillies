namespace PersistenceSqlite.Dtos;

public class ColumnDto
{
    public int Id { get; set; }
    public int TableId { get; set; }
    public int Position { get; set; }
    public required string Name { get; set; }
    public required string DataType { get; set; }
    public bool IsNullable { get; set; }

    // Null when the column does not belong to the primary key.
    public int? PrimaryKeyPosition { get; set; }
}
