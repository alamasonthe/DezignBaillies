namespace PersistenceSqlite.Dtos;

public class ForeignKeyColumnDto
{
    public int Id { get; set; }
    public int ForeignKeyId { get; set; }
    public int Position { get; set; }
    public int SourceColumnId { get; set; }
    public required ColumnDto SourceColumn { get; set; }
    public int ReferencedColumnId { get; set; }
    public required ColumnDto ReferencedColumn { get; set; }
}
