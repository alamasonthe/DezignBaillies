namespace PersistenceSqlite.Dtos;

public class UniqueConstraintDto
{
    public int Id { get; set; }
    public int TableId { get; set; }
    public int Position { get; set; }
    public string? Name { get; set; }
    public bool? IsNameGenerated { get; set; }
    public IList<UniqueConstraintColumnDto> Columns { get; set; } = [];
    public List<SpecificPropertyDto> SpecificProperties { get; set; } = [];
}
