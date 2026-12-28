namespace PersistenceSqlite.Dtos;

public class StoredProcedureDependencyDto : DependencyDto
{
    public int StoredProcedureId { get; set; }
    public int? ReferencedStoredProcedureId { get; set; }
    public StoredProcedureDto? ReferencedStoredProcedure { get; set; }
}
