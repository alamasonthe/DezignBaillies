namespace DezignBaillies.Contracts.Structure;

/// <summary>A part of a structure that the analysis did not read completely.</summary>
public interface IUnreadStructurePart
{
    StructureKindEnum Part { get; set; }
    ReadingStateEnum State { get; set; }

    /// <summary>Why the reading is not complete.</summary>
    string? Reason { get; set; }
}
