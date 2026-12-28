namespace PersistenceSqlite.Dtos;

public class StoredProcedureDto
{
    public int Id { get; set; }
    public int SchemaId { get; set; }
    public int Position { get; set; }
    public required string Name { get; set; }
    public string? Definition { get; set; }
    public IList<ProcedureParameterDto> Parameters { get; set; } = [];
}
