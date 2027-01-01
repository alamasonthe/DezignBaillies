using System.ComponentModel;

namespace DezignBaillies.ViewModels.Workspace;

/// <summary>A row of the side panel.</summary>
public abstract class ListItemViewModel : INotifyPropertyChanged
{
    private bool _isSelected;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Name shown to the user.</summary>
    public required string Name { get; set; }

    /// <summary>Whether the diagram shows this item.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            _isSelected = value;
            NotifyChange(nameof(IsSelected));
        }
    }

    // An empty name refreshes every property.
    protected void NotifyChange(string propertyName) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
