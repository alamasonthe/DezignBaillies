namespace PersistenceSqlite.Dtos;

public class ForeignKeyDto
{
    public int Id { get; set; }
    public int TableId { get; set; }
    public int Position { get; set; }
    public required string Name { get; set; }
    public int ReferencedTableId { get; set; }
    public required TableDto ReferencedTable { get; set; }
    public IList<ForeignKeyColumnDto> ColumnPairs { get; set; } = [];
}
