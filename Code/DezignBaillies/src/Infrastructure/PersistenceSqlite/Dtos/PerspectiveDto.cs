namespace PersistenceSqlite.Dtos;

public class PerspectiveDto
{
    public int Id { get; set; }
    public int DisplayModelId { get; set; }
    public required string Name { get; set; }
    public IList<PerspectiveTableDto> Tables { get; set; } = [];
    public IList<PerspectiveFavoriteColumnDto> FavoriteColumns { get; set; } = [];
}
