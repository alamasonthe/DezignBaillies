namespace DezignBaillies.Contracts.Comparison;

/// <summary>One property of an object, in both databases.</summary>
public interface IPropertyDifference
{
    string Name { get; set; }

    /// <summary>Null when there is no value, or when it was not read.</summary>
    string? ReferenceValue { get; set; }

    /// <summary>Null when there is no value, or when it was not read.</summary>
    string? ComparedValue { get; set; }

    bool IsReferenceRead { get; set; }
    bool IsComparedRead { get; set; }
    PropertyStateEnum State { get; set; }

    /// <summary>A long SQL text, to show line by line.</summary>
    bool IsText { get; set; }
}
