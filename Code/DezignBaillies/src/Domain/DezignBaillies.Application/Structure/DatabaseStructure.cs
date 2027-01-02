using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class DatabaseStructure : IDatabaseStructure
{
    public IList<ITable> Tables { get; set; } = [];
    public IList<IView> Views { get; set; } = [];
    public IList<IStoredProcedure> StoredProcedures { get; set; } = [];
    public IList<IFunction> Functions { get; set; } = [];
    public IDictionary<StructureKindEnum, IStructureReading> Readings { get; set; } = new Dictionary<StructureKindEnum, IStructureReading>();
    public IList<ISpecificDatabaseObject> SpecificDatabaseObjects { get; set; } = [];
    public IList<ISpecificDatabaseObjectReading> SpecificDatabaseObjectReadings { get; set; } = [];
    public string? TextsError { get; set; }
}
