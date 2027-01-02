using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Contracts.Comparison;

/// <summary>An object that is not the same in both databases, or that cannot be compared.</summary>
public interface IDatabaseObjectDifference
{
    DatabaseObjectTypeEnum DatabaseObjectType { get; set; }

    /// <summary>The type of a specific object, as its module writes it. Null for the other objects.</summary>
    string? SpecificDatabaseObjectType { get; set; }

    /// <summary>Title of a list of these specific objects. Null for the other objects.</summary>
    string? SpecificDatabaseObjectTypePluralName { get; set; }

    string? SchemaName { get; set; }

    /// <summary>The type of the table or of the view that contains the object, or null.</summary>
    DatabaseObjectTypeEnum? OwnerType { get; set; }

    string? OwnerName { get; set; }

    /// <summary>Empty when the database does not give any name, which can happen for a constraint.</summary>
    string Name { get; set; }

    DifferenceEnum State { get; set; }

    /// <summary>Only a detail without effect on the data, for example a name that the database chose.</summary>
    bool IsMinor { get; set; }

    /// <summary>Why the object cannot be compared, or null.</summary>
    ObstacleEnum? Obstacle { get; set; }

    /// <summary>What the analysis said about a partial reading, or null.</summary>
    string? ReadingReason { get; set; }

    /// <summary>All the properties, even the identical ones. An object of only one database is described on its side.</summary>
    IList<IPropertyDifference> Properties { get; set; }

    /// <summary>The columns, the keys and the other objects inside a table or a view that is in only one database. They have no other line in the result.</summary>
    IList<IDatabaseObjectDifference> Parts { get; set; }

    /// <summary>The object in the structure of the reference, for example an ITable or an IColumn. Null when it is not there.</summary>
    object? ReferenceObject { get; set; }

    object? ComparedObject { get; set; }

    /// <summary>The table or the view that contains the object in the reference. Null when the object has no owner or when the owner is not there.</summary>
    object? ReferenceOwner { get; set; }

    object? ComparedOwner { get; set; }
}
