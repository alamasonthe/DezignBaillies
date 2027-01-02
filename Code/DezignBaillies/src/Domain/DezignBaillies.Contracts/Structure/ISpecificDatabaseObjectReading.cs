namespace DezignBaillies.Contracts.Structure;

/// <summary>How the analysis read the specific objects of one type. A type without object still has its reading, because "none" is not "not read".</summary>
public interface ISpecificDatabaseObjectReading
{
    /// <summary>The text that the objects of this type carry, for example "Extension".</summary>
    string SpecificDatabaseObjectType { get; set; }

    /// <summary>Title of a list of these objects, for example "Extensions".</summary>
    string SpecificDatabaseObjectTypePluralName { get; set; }

    ReadingStateEnum State { get; set; }

    /// <summary>Why the reading is not complete, or null when it is.</summary>
    string? Reason { get; set; }
}
