using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Comparison;

public class DatabaseObjectDifference : IDatabaseObjectDifference
{
    public DatabaseObjectTypeEnum DatabaseObjectType { get; set; }
    public string? SpecificDatabaseObjectType { get; set; }
    public string? SpecificDatabaseObjectTypePluralName { get; set; }
    public string? SchemaName { get; set; }
    public DatabaseObjectTypeEnum? OwnerType { get; set; }
    public string? OwnerName { get; set; }
    public string Name { get; set; } = "";
    public DifferenceEnum State { get; set; }
    public bool IsMinor { get; set; }
    public ObstacleEnum? Obstacle { get; set; }
    public string? ReadingReason { get; set; }
    public IList<IPropertyDifference> Properties { get; set; } = [];
    public IList<IDatabaseObjectDifference> Parts { get; set; } = [];
    public object? ReferenceObject { get; set; }
    public object? ComparedObject { get; set; }
    public object? ReferenceOwner { get; set; }
    public object? ComparedOwner { get; set; }
}
