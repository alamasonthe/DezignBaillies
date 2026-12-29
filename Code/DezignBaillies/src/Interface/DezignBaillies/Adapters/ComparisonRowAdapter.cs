using DezignBaillies.Contracts.Comparison;

namespace DezignBaillies.Adapters;

/// <summary>One line of the list of differences: a section, an object, or a part of the object above it.</summary>
public class ComparisonRowAdapter
{
    /// <summary>Null for a section, and for an object that is the same itself but has different parts.</summary>
    public IDifference? Difference { get; set; }

    /// <summary>Finds the same line again in a new list.</summary>
    public string Key { get; set; } = "";

    /// <summary>What the part is, in words. Empty for the other lines, because their section tells it.</summary>
    public string Kind { get; set; } = "";

    public required string Name { get; set; }

    /// <summary>Number of differences in the section or in the object. Null when the line is one difference.</summary>
    public int? Count { get; set; }

    public string CountText => Count is null ? "" : $" ({Count})";

    /// <summary>Empty for a section, and for an object that is the same itself.</summary>
    public string Result { get; set; } = "";

    /// <summary>Null without a result.</summary>
    public DifferenceEnum? State { get; set; }

    /// <summary>0 for a section, 1 for an object, 2 for a part. An indentation only means "belongs to".</summary>
    public int Level { get; set; }

    /// <summary>The different parts of an object, even when they are hidden in the list.</summary>
    public IList<ComparisonRowAdapter> Parts { get; set; } = [];

    /// <summary>There are lines below, even when they are hidden.</summary>
    public bool HasParts { get; set; }

    public bool IsExpanded { get; set; }
    public string ExpanderName => $"{(IsExpanded ? "Collapse" : "Expand")} {Name}";

    /// <summary>The whole line with full names, for the tooltip and the screen readers.</summary>
    public string Description { get; set; } = "";
}
