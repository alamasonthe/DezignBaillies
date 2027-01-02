namespace DezignBaillies.Contracts.Structure;

public interface IDatabaseStructure
{
    IList<ITable> Tables { get; set; }
    IList<IView> Views { get; set; }
    IList<IStoredProcedure> StoredProcedures { get; set; }
    IList<IFunction> Functions { get; set; }

    /// <summary>How each part was read. A part is absent when the analysis was made by a version that did not know it.</summary>
    IDictionary<StructureKindEnum, IStructureReading> Readings { get; set; }

    /// <summary>The objects that the domain does not describe, whatever their type.</summary>
    IList<ISpecificDatabaseObject> SpecificDatabaseObjects { get; set; }

    /// <summary>How the objects of each specific type were read, in the order to show. Every specific object has the reading of its type.</summary>
    IList<ISpecificDatabaseObjectReading> SpecificDatabaseObjectReadings { get; set; }

    /// <summary>Why some saved SQL texts cannot be read, or null. The names, the columns and the links do not depend on them.</summary>
    string? TextsError { get; set; }
}
