using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Adapters;

/// <summary>A table, whose name follows the name of its schema when the database has several schemas.</summary>
public class TableItemAdapter : ListItemAdapter
{
    private bool _canAdd;
    private bool _isAdded;

    public required ITable Table { get; set; }

    /// <summary>Id of the table in the diagrams.</summary>
    public required string Id { get; set; }

    /// <summary>Whether the table can be added to the perspective being edited.</summary>
    public bool CanAdd
    {
        get => _canAdd;
        set
        {
            _canAdd = value;
            NotifyChange(nameof(CanAdd));
        }
    }

    /// <summary>Whether the table belongs to the perspective being edited.</summary>
    public bool IsAdded
    {
        get => _isAdded;
        set
        {
            _isAdded = value;
            NotifyChange(nameof(IsAdded));
        }
    }
}
