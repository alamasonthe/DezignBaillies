using DezignBaillies.ViewModels.Sections;

namespace DezignBaillies.ViewModels.Workspace;

/// <summary>One line of the objects of a database: the heading of a kind of objects, or one object.</summary>
public class ObjectRowViewModel : ISectionRowViewModel
{
    public required string Key { get; set; }

    public required string Name { get; set; }

    public int Level { get; set; }

    public bool HasParts { get; set; }

    public bool IsExpanded { get; set; }

    public string ExpanderName => $"{(IsExpanded ? "Collapse" : "Expand")} {Name}";

    /// <summary>The number of objects under a heading. Empty for an object.</summary>
    public string CountText { get; set; } = "";

    /// <summary>The whole line, for the screen readers.</summary>
    public string Description => CountText.Length == 0 ? Name : $"{Name}, {CountText}";

    /// <summary>The table, the view, the procedure or the function. Null for a heading.</summary>
    public AddableItemViewModel? Item { get; set; }

    /// <summary>Whether the object has rows to show.</summary>
    public bool HasData => Item is TableItemViewModel or DependentItemViewModel { HasData: true };
}
