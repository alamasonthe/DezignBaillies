using System.ComponentModel;
using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Adapters;

public class TableItemAdapter : INotifyPropertyChanged
{
    private bool _isSelected;

    public event PropertyChangedEventHandler? PropertyChanged;

    public required ITable Table { get; set; }

    /// <summary>Name of the table, after the name of its schema when the database has several schemas.</summary>
    public required string Name { get; set; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }
}
