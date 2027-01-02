using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class SpecificDatabaseObjectReading : ISpecificDatabaseObjectReading
{
    public required string SpecificDatabaseObjectType { get; set; }
    public required string SpecificDatabaseObjectTypePluralName { get; set; }
    public ReadingStateEnum State { get; set; }
    public string? Reason { get; set; }
}
