using DezignBaillies.Contracts.Comparison;

namespace DezignBaillies.Application.Comparison;

public class PropertyDifference : IPropertyDifference
{
    public required string Name { get; set; }
    public string? ReferenceValue { get; set; }
    public string? ComparedValue { get; set; }
    public bool IsReferenceRead { get; set; } = true;
    public bool IsComparedRead { get; set; } = true;
    public PropertyStateEnum State { get; set; }
    public bool IsText { get; set; }
}
