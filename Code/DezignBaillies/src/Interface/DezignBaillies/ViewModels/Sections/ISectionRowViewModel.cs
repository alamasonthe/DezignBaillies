namespace DezignBaillies.ViewModels.Sections;

/// <summary>One line of a list with sections: the heading of a section, or a line below it.</summary>
public interface ISectionRowViewModel
{
    /// <summary>Finds the same line again in a new list.</summary>
    string Key { get; set; }

    /// <summary>0 for the heading of a section, then 1 more for each line that a line belongs to.</summary>
    int Level { get; set; }

    /// <summary>There are lines below, even when they are hidden.</summary>
    bool HasParts { get; set; }

    bool IsExpanded { get; set; }
}
