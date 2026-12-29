using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Comparison;

/// <summary>
/// Common form of every object of a structure. The comparison only knows this form, so a new kind of object only needs a conversion.
/// </summary>
internal class ComparableElement
{
    /// <summary>The object of the structure that this element describes.</summary>
    public required object Source { get; set; }

    public required string Kind { get; set; }

    /// <summary>Several objects of this kind.</summary>
    public required string PluralKind { get; set; }

    /// <summary>The part of the analysis that reads the objects of this kind.</summary>
    public StructureKindEnum Part { get; set; }

    public string SchemaName { get; set; } = "";
    public required string Name { get; set; }

    /// <summary>False when the database chose the name or does not give it. The object is then recognized by its content.</summary>
    public bool HasOwnName { get; set; } = true;

    /// <summary>What recognizes an object without its own name, or null when it was not read.</summary>
    public string? Content { get; set; }

    /// <summary>Describes the object in one line inside its owner.</summary>
    public string? Summary { get; set; }

    public IList<ComparableProperty> Properties { get; set; } = [];
    public IList<ComparableElement> Children { get; set; } = [];
}

internal class ComparableProperty
{
    public required string Name { get; set; }
    public string? Value { get; set; }

    /// <summary>The value exists, but the database does not give it, for example an encrypted text.</summary>
    public bool IsUnreadable { get; set; }

    /// <summary>The part of the analysis that reads this property. Null when it always comes with its object.</summary>
    public StructureKindEnum? Part { get; set; }

    /// <summary>The spacing does not matter.</summary>
    public bool IsSql { get; set; }

    /// <summary>A long SQL text, to show line by line.</summary>
    public bool IsText { get; set; }

    /// <summary>A difference has no effect on the data.</summary>
    public bool IsMinor { get; set; }
}
