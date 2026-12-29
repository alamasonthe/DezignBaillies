using DezignBaillies.Contracts.Comparison;

namespace DezignBaillies.Application.Comparison;

public class Difference : IDifference
{
    public required string Kind { get; set; }
    public string GroupName { get; set; } = "";
    public string SchemaName { get; set; } = "";
    public string? OwnerName { get; set; }
    public string? OwnerKind { get; set; }
    public required string Name { get; set; }
    public DifferenceEnum State { get; set; }
    public bool IsMinor { get; set; }
    public string? Reason { get; set; }
    public IList<IPropertyDifference> Properties { get; set; } = [];
    public object? ReferenceObject { get; set; }
    public object? ComparedObject { get; set; }
    public object? ReferenceOwner { get; set; }
    public object? ComparedOwner { get; set; }
}
