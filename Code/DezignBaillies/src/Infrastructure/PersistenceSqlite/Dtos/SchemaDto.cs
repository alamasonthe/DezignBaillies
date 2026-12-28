namespace PersistenceSqlite.Dtos;

public class SchemaDto
{
    public int Id { get; set; }
    public int DatabaseId { get; set; }
    public int Position { get; set; }
    public required string Name { get; set; }
    public IList<TableDto> Tables { get; set; } = [];
    public IList<ViewDto> Views { get; set; } = [];
    public IList<StoredProcedureDto> StoredProcedures { get; set; } = [];
    public IList<FunctionDto> Functions { get; set; } = [];
}
