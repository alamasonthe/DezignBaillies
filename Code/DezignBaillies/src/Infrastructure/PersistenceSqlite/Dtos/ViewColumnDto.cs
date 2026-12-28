namespace PersistenceSqlite.Dtos;

public class ViewColumnDto
{
    public int Id { get; set; }
    public int ViewId { get; set; }
    public int Position { get; set; }
    public required string Name { get; set; }
    public required string DataType { get; set; }
    public bool IsNullable { get; set; }
}
