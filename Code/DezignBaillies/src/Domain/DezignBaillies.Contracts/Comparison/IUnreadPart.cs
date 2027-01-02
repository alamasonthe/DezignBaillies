using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Contracts.Comparison;

/// <summary>A part of the structures that at least one analysis did not read completely.</summary>
public interface IUnreadPart
{
    StructureKindEnum Part { get; set; }

    /// <summary>The type whose objects were not all read, when the part is the specific objects. Null when it is all their types.</summary>
    string? SpecificDatabaseObjectType { get; set; }

    /// <summary>Title of a list of the objects of this type, or null without type.</summary>
    string? SpecificDatabaseObjectTypePluralName { get; set; }

    ReadingStateEnum ReferenceState { get; set; }
    string? ReferenceReason { get; set; }
    ReadingStateEnum ComparedState { get; set; }
    string? ComparedReason { get; set; }

    /// <summary>The analysis was saved before the application could read this part. Its reading then has no reason.</summary>
    bool IsReferenceOutdated { get; set; }

    bool IsComparedOutdated { get; set; }
}
