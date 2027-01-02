using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Comparison;

/// <summary>
/// Common form of every object of a structure. The comparison only knows this form, so a new type of object only needs a conversion.
/// </summary>
internal class ComparableElement
{
    /// <summary>The object of the structure that this element describes.</summary>
    public required object Source { get; set; }

    public DatabaseObjectTypeEnum DatabaseObjectType { get; set; }

    /// <summary>Null when the object is not specific.</summary>
    public string? SpecificDatabaseObjectType { get; set; }

    /// <summary>Null when the object is not specific.</summary>
    public string? SpecificDatabaseObjectTypePluralName { get; set; }

    /// <summary>The part of the analysis that reads the objects of this type.</summary>
    public StructureKindEnum Part { get; set; }

    public string? SchemaName { get; set; }

    /// <summary>Null when the database does not give it.</summary>
    public string? Name { get; set; }

    /// <summary>False when the database chose the name or does not give it. The object is then recognized by its content.</summary>
    public bool HasOwnName { get; set; } = true;

    /// <summary>What recognizes an object without its own name, or null when it was not read.</summary>
    public string? Content { get; set; }

    public IList<ComparableProperty> Properties { get; set; } = [];
    public IList<ComparableElement> Children { get; set; } = [];

    /// <summary>Only two objects of the same type can be the same one.</summary>
    public (DatabaseObjectTypeEnum, string?) Type => (DatabaseObjectType, SpecificDatabaseObjectType);
}

internal class ComparableProperty
{
    public ComparedPropertyEnum Property { get; set; }

    /// <summary>The column, the parameter or the specific property that has the value, or null when it is the object itself.</summary>
    public object? Item { get; set; }

    /// <summary>Distinguishes the items of an object, or null without item.</summary>
    public string? ItemName { get; set; }

    /// <summary>Equal in both databases when the property is the same. It is never shown. Null when there is no value, or when it was not read.</summary>
    public object? Value { get; set; }

    /// <summary>The value exists, but the database does not give it, for example an encrypted text.</summary>
    public bool IsUnreadable { get; set; }

    /// <summary>The part of the analysis that reads this property. Null when it always comes with its object.</summary>
    public StructureKindEnum? Part { get; set; }

    /// <summary>The spacing does not matter.</summary>
    public bool IsSql { get; set; }

    /// <summary>A difference has no effect on the data.</summary>
    public bool IsMinor { get; set; }

    public (ComparedPropertyEnum, string?) Key => (Property, ItemName);
}
