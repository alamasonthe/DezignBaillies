namespace DezignBaillies.Contracts.Databases;

/// <summary>How well one part of a structure was read. Without it, "none" and "not read" would look the same.</summary>
public interface IStructureReading
{
    ReadingStateEnum State { get; set; }

    /// <summary>Why the reading is not complete, or null when it is.</summary>
    string? Reason { get; set; }
}
