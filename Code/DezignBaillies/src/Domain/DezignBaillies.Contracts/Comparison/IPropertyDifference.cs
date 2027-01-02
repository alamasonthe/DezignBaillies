namespace DezignBaillies.Contracts.Comparison;

/// <summary>One property of an object, in both databases. The objects of the difference give the values.</summary>
public interface IPropertyDifference
{
    ComparedPropertyEnum Property { get; set; }

    /// <summary>The IColumn, the IProcedureParameter or the ISpecificDatabaseObjectProperty that this property is about. Null when the object itself has the value, or when it is not there.</summary>
    object? ReferenceItem { get; set; }

    object? ComparedItem { get; set; }

    bool IsReferenceRead { get; set; }
    bool IsComparedRead { get; set; }
    PropertyStateEnum State { get; set; }
}
