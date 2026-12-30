using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class SpecificObject : ISpecificObject
{
    public string SchemaName { get; set; } = "";
    public required string Name { get; set; }
    public ITable? Table { get; set; }
    public IView? View { get; set; }
    public IList<ISpecificProperty> Properties { get; set; } = [];
    public string? Definition { get; set; }
    public bool IsDefinitionReadable { get; set; } = true;
}
