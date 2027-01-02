namespace PersistenceSqlite.Dtos;

public class StoredProcedureDto
{
    public int Id { get; set; }
    public int DatabaseId { get; set; }
    public int Position { get; set; }
    public string? SchemaName { get; set; }
    public required string Name { get; set; }
    public string? Definition { get; set; }
    public IList<ProcedureParameterDto> Parameters { get; set; } = [];

    // Distinguishes a procedure that uses nothing from a procedure whose dependencies were not read.
    public bool AreDependenciesKnown { get; set; }
    public string? DependenciesError { get; set; }
    public IList<StoredProcedureDependencyDto> Dependencies { get; set; } = [];
}
