namespace PersistenceSqlite.Dtos;

// The column is not referenced by its identifier, because each analysis replaces the structure.
public class FavoriteColumnDto
{
    public int Id { get; set; }
    public int DisplayModelId { get; set; }
    public required string SchemaName { get; set; }
    public required string TableName { get; set; }
    public required string ColumnName { get; set; }
}
