namespace DezignBaillies.Contracts.Comparison;

/// <summary>An object that is not the same in both databases, or that cannot be compared.</summary>
public interface IDifference
{
    /// <summary>What the object is, for example "Table" or "Column". The kinds are texts, so a module could bring its own ones.</summary>
    string Kind { get; set; }

    /// <summary>Title of the group of objects that contains this one, for example "Tables" for a table and for its fields.</summary>
    string GroupName { get; set; }

    string SchemaName { get; set; }

    /// <summary>The table or the view that contains the object, or null.</summary>
    string? OwnerName { get; set; }

    /// <summary>Kind of the owner, or null.</summary>
    string? OwnerKind { get; set; }

    string Name { get; set; }
    DifferenceEnum State { get; set; }

    /// <summary>Only a detail without effect on the data, for example the order of the columns.</summary>
    bool IsMinor { get; set; }

    /// <summary>Why the object cannot be compared, or null.</summary>
    string? Reason { get; set; }

    /// <summary>All the properties, even the identical ones. An object of only one database is described on its side.</summary>
    IList<IPropertyDifference> Properties { get; set; }

    /// <summary>The object in the structure of the reference, for example an ITable or an IColumn. Null when it is not there.</summary>
    object? ReferenceObject { get; set; }

    object? ComparedObject { get; set; }

    /// <summary>The table or the view that contains the object in the reference. Null when the object has no owner or when the owner is not there.</summary>
    object? ReferenceOwner { get; set; }

    object? ComparedOwner { get; set; }
}
