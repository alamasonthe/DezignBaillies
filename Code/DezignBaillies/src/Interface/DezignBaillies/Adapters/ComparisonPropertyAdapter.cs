namespace DezignBaillies.Adapters;

/// <summary>One property of the selected object, in both databases.</summary>
public class ComparisonPropertyAdapter
{
    public required string Name { get; set; }
    public required string ReferenceText { get; set; }
    public required string ComparedText { get; set; }
    public bool IsDifferent { get; set; }

    /// <summary>For the screen readers.</summary>
    public string Description { get; set; } = "";
}
