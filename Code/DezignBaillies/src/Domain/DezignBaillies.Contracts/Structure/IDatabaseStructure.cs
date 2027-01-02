namespace DezignBaillies.Contracts.Structure;

public interface IDatabaseStructure
{
    IList<ITable> Tables { get; set; }
    IList<IView> Views { get; set; }
    IList<IProcedure> Procedures { get; set; }
    IList<IFunction> Functions { get; set; }

    /// <summary>What the analysis did not read completely, with the reason. Empty when it read everything, null when an older version made the analysis.</summary>
    IList<IUnreadStructurePart>? UnreadParts { get; set; }

    /// <summary>The objects that the domain does not describe, whatever their type.</summary>
    IList<ISpecificDatabaseObject> SpecificDatabaseObjects { get; set; }

    /// <summary>How the objects of each specific type were read, in the order to show. Every specific object has the reading of its type.</summary>
    IList<ISpecificDatabaseObjectReading> SpecificDatabaseObjectReadings { get; set; }

    /// <summary>Why some saved SQL texts cannot be read, or null. The names, the columns and the links do not depend on them.</summary>
    string? TextsError { get; set; }
}
