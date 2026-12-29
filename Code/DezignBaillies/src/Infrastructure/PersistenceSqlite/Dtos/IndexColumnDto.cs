namespace PersistenceSqlite.Dtos;

public class IndexColumnDto
{
    public int Id { get; set; }
    public int IndexId { get; set; }
    public int Position { get; set; }

    // Both are null when an expression is indexed.
    public int? ColumnId { get; set; }
    public ColumnDto? Column { get; set; }
    public int? ViewColumnId { get; set; }
    public ViewColumnDto? ViewColumn { get; set; }
    public string? Expression { get; set; }
    public bool IsDescending { get; set; }
}
