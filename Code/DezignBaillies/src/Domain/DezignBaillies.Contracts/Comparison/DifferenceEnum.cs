namespace DezignBaillies.Contracts.Comparison;

/// <summary>Always read from the reference to the compared database.</summary>
public enum DifferenceEnum
{
    OnlyInReference,
    OnlyInCompared,
    Different,

    /// <summary>At least one of the two analyses could not read enough to tell.</summary>
    NotComparable
}
