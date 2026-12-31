using DezignBaillies.Contracts.Comparison;

namespace DezignBaillies.Application.Comparison;

public class PropertyDifference : IPropertyDifference
{
    public ComparedPropertyEnum Property { get; set; }
    public object? ReferenceItem { get; set; }
    public object? ComparedItem { get; set; }
    public bool IsReferenceRead { get; set; } = true;
    public bool IsComparedRead { get; set; } = true;
    public PropertyStateEnum State { get; set; }
}
