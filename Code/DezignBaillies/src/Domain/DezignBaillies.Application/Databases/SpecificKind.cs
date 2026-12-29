using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class SpecificKind : ISpecificKind
{
    public required string Name { get; set; }
    public required string PluralName { get; set; }
    public required IStructureReading Reading { get; set; }
    public IList<ISpecificObject> Objects { get; set; } = [];
}
