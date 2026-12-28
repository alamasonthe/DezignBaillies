namespace PersistenceSqlite.Dtos;

// The table is not referenced by its identifier, because each analysis replaces the structure.
public class PerspectiveTableDto
{
    public int Id { get; set; }
    public int PerspectiveId { get; set; }
    public int Position { get; set; }
    public required string SchemaName { get; set; }
    public required string TableName { get; set; }
}
