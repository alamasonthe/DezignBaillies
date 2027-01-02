namespace PersistenceSqlite.Dtos;

public class CheckConstraintDto
{
    public int Id { get; set; }
    public int TableId { get; set; }
    public int Position { get; set; }
    public string? Name { get; set; }

    // Only for the analyses of the previous versions. It is now a specific property.
    public bool? IsNameGenerated { get; set; }
    public string? Expression { get; set; }
    public List<SpecificDatabaseObjectPropertyDto> SpecificDatabaseObjectProperties { get; set; } = [];
}
