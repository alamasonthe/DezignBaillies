using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Contracts.Comparison;

/// <summary>A part of the structures that at least one analysis did not read completely.</summary>
public interface IUnreadPart
{
    StructureKindEnum Part { get; set; }

    /// <summary>The kind whose objects were not all read, when the part is the specific objects. Null when it is all the specific kinds.</summary>
    ISpecificKind? SpecificKind { get; set; }

    IStructureReading Reference { get; set; }
    IStructureReading Compared { get; set; }

    /// <summary>The analysis was saved before the application could read this part. Its reading then has no reason.</summary>
    bool IsReferenceOutdated { get; set; }

    bool IsComparedOutdated { get; set; }
}
