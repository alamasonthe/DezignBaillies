using System.ComponentModel;
using DezignBaillies.Contracts.Comparison;

namespace DezignBaillies.ViewModels.Comparison;

/// <summary>One result of the comparison that the user can show or hide.</summary>
public class ComparisonFilterViewModel : INotifyPropertyChanged
{
    private bool _isShown = true;

    public event PropertyChangedEventHandler? PropertyChanged;

    public DifferenceEnum State { get; set; }

    /// <summary>For example "Only in Shop DEV".</summary>
    public string Name { get; set; } = "";

    /// <summary>Number of the differences that match the search.</summary>
    public int Count { get; set; }

    public string Text => $"{Name} ({Count})";

    /// <summary>The same text with a shorter name of the database.</summary>
    public string ShortText { get; set; } = "";

    /// <summary>An empty result has nothing to show or hide.</summary>
    public bool IsUseful { get; set; }

    public bool IsShown
    {
        get => _isShown;
        set
        {
            _isShown = value;
            NotifyChange(nameof(IsShown));
        }
    }

    public void Take(string name, string shortName, int count, bool isUseful)
    {
        IsUseful = isUseful;
        Name = name;
        ShortText = $"{shortName} ({count})";
        Count = count;
        NotifyChange("");
    }

    private void NotifyChange(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
