using System.ComponentModel;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.ViewModels.Sections;

namespace DezignBaillies.ViewModels.Comparison;

/// <summary>One line of the list of differences: a section, an object, or a part of the object above it.</summary>
public class ComparisonRowViewModel : INotifyPropertyChanged, ISectionRowViewModel
{
    private bool? _isChosen;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The user wants these differences in the script, or not.</summary>
    public event Action<ComparisonRowViewModel, bool>? ChoiceRequested;

    /// <summary>The differences of this line and of the ones below it, without the ones that the search or the filters hide.</summary>
    public IList<IDatabaseObjectDifference> Differences { get; set; } = [];

    public bool CanChoose => Differences.Count > 0;

    /// <summary>Null when only some of the differences are in the script. The next click then chooses all of them.</summary>
    public bool? IsChosen
    {
        get => _isChosen;
        set => ChoiceRequested?.Invoke(this, value == true || _isChosen is null);
    }

    internal void ShowChoice(bool? isChosen)
    {
        _isChosen = isChosen;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsChosen)));
    }

    /// <summary>Null for a section, and for an object that is the same itself but has different parts.</summary>
    public IDatabaseObjectDifference? Difference { get; set; }

    /// <summary>What an analysis did not read, or null for the other lines.</summary>
    public IUnreadPart? UnreadPart { get; set; }

    /// <summary>Finds the same line again in a new list.</summary>
    public string Key { get; set; } = "";

    /// <summary>What the part is, in words. Empty for the other lines, because their section tells it.</summary>
    public string DatabaseObjectType { get; set; } = "";

    public required string Name { get; set; }

    /// <summary>Number of differences in the section or in the object. Null when the line is one difference.</summary>
    public int? Count { get; set; }

    public string CountText => Count is null ? "" : $" ({Count})";

    /// <summary>Empty for a section, and for an object that is the same itself.</summary>
    public string Result { get; set; } = "";

    /// <summary>Null without a result.</summary>
    public DifferenceEnum? State { get; set; }

    /// <summary>What a part is in the reference, in a few words. Empty for the other lines.</summary>
    public string ReferenceSummary { get; set; } = "";

    /// <summary>What a part is in the compared database, in a few words. Empty for the other lines.</summary>
    public string ComparedSummary { get; set; } = "";

    public string SummaryDescription => $"{Description}. Reference: {ReferenceSummary}. Compared: {ComparedSummary}.";

    /// <summary>0 for a section, 1 for an object, 2 for a part. An indentation only means "belongs to".</summary>
    public int Level { get; set; }

    /// <summary>The different parts of an object, even when they are hidden in the list.</summary>
    public IList<ComparisonRowViewModel> Parts { get; set; } = [];

    /// <summary>There are lines below, even when they are hidden.</summary>
    public bool HasParts { get; set; }

    public bool IsExpanded { get; set; }
    public string ExpanderName => $"{(IsExpanded ? "Collapse" : "Expand")} {Name}";

    /// <summary>The whole line with full names, for the tooltip and the screen readers.</summary>
    public string Description { get; set; } = "";
}
