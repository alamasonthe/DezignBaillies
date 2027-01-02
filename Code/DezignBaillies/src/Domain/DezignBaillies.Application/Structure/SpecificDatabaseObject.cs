using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class SpecificDatabaseObject : ISpecificDatabaseObject
{
    public required string SpecificDatabaseObjectType { get; set; }
    public string? SchemaName { get; set; }
    public required string Name { get; set; }
    public ITable? Table { get; set; }
    public IView? View { get; set; }
    public IList<ISpecificDatabaseObjectProperty> Properties { get; set; } = [];
    public string? Definition { get; set; }
    public bool IsDefinitionReadable { get; set; } = true;
}
