using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class DatabaseStructure : IDatabaseStructure
{
    public IList<ISchema> Schemas { get; set; } = [];
    public IDictionary<StructureKindEnum, IStructureReading> Readings { get; set; } = new Dictionary<StructureKindEnum, IStructureReading>();
    public IList<ISpecificKind> SpecificKinds { get; set; } = [];
    public string? TextsError { get; set; }
}
