using System.ComponentModel;
using DezignBaillies.Adapters;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Dtos;

namespace DezignBaillies.ViewModels.Comparison;

/// <summary>What is different in the selected line of the list: its values, its SQL texts, or its parts.</summary>
public class DifferenceDetailsViewModel(IDatabaseComparisonService comparisons) : INotifyPropertyChanged
{
    private ComparisonRowViewModel? _selectedRow;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string ReferenceName { get; set; } = "";

    public string ComparedName { get; set; } = "";

    public void Show(ComparisonRowViewModel? row)
    {
        _selectedRow = row;
        NotifyChange();
    }

    private IDifference? Selected => _selectedRow?.Difference;

    public bool HasSelection => _selectedRow is not null;

    /// <summary>False for an object that is the same itself. Its parts tell the differences.</summary>
    public bool HasDetails => Selected is not null;

    /// <summary>The different parts of the selected object.</summary>
    public IList<ComparisonRowViewModel> Parts => _selectedRow?.Parts ?? [];

    /// <summary>There are values to show with one column for each database.</summary>
    public bool HasValues => HasDetails || Parts.Count > 0;

    public string Title => Selected is { } difference ? DifferenceAdapter.GetTitle(difference) : _selectedRow?.Key ?? "";

    /// <summary>What the difference means, in one sentence with the names of the databases.</summary>
    public string Explanation => Selected switch
    {
        null when _selectedRow is { Level: 0 } => "Select a line of this section to see what is different.",
        null when _selectedRow is not null => "It exists in both databases, but these parts are not the same. Select one to see its details.",
        null => "",
        { State: DifferenceEnum.OnlyInReference } => $"It exists in \"{ReferenceName}\", but not in \"{ComparedName}\".",
        { State: DifferenceEnum.OnlyInCompared } => $"It exists in \"{ComparedName}\", but not in \"{ReferenceName}\".",
        { State: DifferenceEnum.NotComparable } difference => $"Cannot be compared. {difference.Reason}",
        { IsMinor: true } => "It exists in both databases. Only a detail without effect on the data is different.",
        _ => "It exists in both databases, but it is not the same."
    };

    /// <summary>The different ones are first.</summary>
    public IList<ComparisonPropertyDto> Properties => Selected?.Properties.Where(property => !property.IsText || !PropertyDifferenceAdapter.HasText(property))
        .Select(property => PropertyDifferenceAdapter.Create(property, Selected, ReferenceName, ComparedName)).OrderByDescending(property => property.IsDifferent).ToList() ?? [];

    /// <summary>The SQL texts of the selected object, line by line, or null.</summary>
    public IList<(string? ReferenceLine, string? ComparedLine, bool IsDifferent)>? Lines =>
        Selected?.Properties.FirstOrDefault(property => property.IsText && PropertyDifferenceAdapter.HasText(property)) is { } text ? comparisons.CompareLines(text) : null;

    /// <summary>The SQL dialect of both databases, or null.</summary>
    public ISqlSyntax? SqlSyntax { get; set; }

    // An empty name means all the properties.
    private void NotifyChange(string name = "") => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
