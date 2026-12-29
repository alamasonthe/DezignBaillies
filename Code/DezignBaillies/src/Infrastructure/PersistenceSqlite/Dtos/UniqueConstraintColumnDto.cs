namespace PersistenceSqlite.Dtos;

public class UniqueConstraintColumnDto
{
    public int Id { get; set; }
    public int UniqueConstraintId { get; set; }
    public int Position { get; set; }
    public int ColumnId { get; set; }
    public required ColumnDto Column { get; set; }
}
