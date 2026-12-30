namespace DezignBaillies.Contracts.Structure;

public enum ReadingStateEnum
{
    /// <summary>An empty list does not mean that the database has none.</summary>
    NotRead,

    /// <summary>Some objects, or some of their details, are missing.</summary>
    Partial,
    Complete
}
