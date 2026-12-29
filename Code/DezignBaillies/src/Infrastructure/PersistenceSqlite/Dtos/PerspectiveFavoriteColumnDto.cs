namespace PersistenceSqlite.Dtos;

// The table is not referenced, because a favorite stays when its table leaves the perspective.
public class PerspectiveFavoriteColumnDto
{
    public int Id { get; set; }
    public int PerspectiveId { get; set; }
    public required string SchemaName { get; set; }
    public required string TableName { get; set; }
    public required string ColumnName { get; set; }
}
