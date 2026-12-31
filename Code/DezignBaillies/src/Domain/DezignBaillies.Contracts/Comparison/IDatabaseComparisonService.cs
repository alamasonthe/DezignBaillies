using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Contracts.Comparison;

public interface IDatabaseComparisonService
{
    /// <summary>Tells whether two saved databases are different ones of the same type.</summary>
    bool CanCompare(IDatabase reference, IDatabase compared);

    /// <summary>Compares the last saved analyses, without reading the databases themselves.</summary>
    /// <returns>Null when one of the databases was never analyzed.</returns>
    Task<IDatabaseComparison?> CompareAsync(IDatabase reference, IDatabase compared);

    /// <summary>Puts the lines of two texts side by side. A line is null where the other text has one more.</summary>
    /// <param name="state">What the comparison found for these two texts.</param>
    IList<(string? ReferenceLine, string? ComparedLine, bool IsDifferent)> CompareLines(string? referenceText, string? comparedText, PropertyStateEnum state);
}
