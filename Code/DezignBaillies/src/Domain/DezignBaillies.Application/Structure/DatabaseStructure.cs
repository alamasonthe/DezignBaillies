using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class DatabaseStructure : IDatabaseStructure
{
    public IList<ITable> Tables { get; set; } = [];
    public IList<IView> Views { get; set; } = [];
    public IList<IProcedure> Procedures { get; set; } = [];
    public IList<IFunction> Functions { get; set; } = [];
    public IList<IUnreadStructurePart>? UnreadParts { get; set; }
    public IList<ISpecificDatabaseObject> SpecificDatabaseObjects { get; set; } = [];
    public IList<ISpecificDatabaseObjectReading> SpecificDatabaseObjectReadings { get; set; } = [];
    public string? TextsError { get; set; }
}
