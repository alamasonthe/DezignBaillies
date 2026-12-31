namespace DezignBaillies.Contracts.Comparison;

/// <summary>Why an object cannot be compared.</summary>
public enum ObstacleEnum
{
    /// <summary>It was not found in the other database, whose analysis did not read everything.</summary>
    PartialReading,

    /// <summary>It was not found in the other database, whose analysis was saved before the application could tell what it did not read.</summary>
    OutdatedAnalysis,

    /// <summary>It has no name of its own, and its content was not read.</summary>
    UnknownIdentity,

    /// <summary>It is in both databases, but at least one does not give all its content.</summary>
    UnreadableContent
}
