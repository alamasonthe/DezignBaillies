using DezignBaillies.Contracts.Structure;

namespace PersistenceSqlite.Dtos;

public class ProcedureParameterDto
{
    public int Id { get; set; }
    public int StoredProcedureId { get; set; }
    public int Position { get; set; }
    public required string Name { get; set; }
    public required string DataType { get; set; }
    public RoutineParameterModeEnum Direction { get; set; }
}
