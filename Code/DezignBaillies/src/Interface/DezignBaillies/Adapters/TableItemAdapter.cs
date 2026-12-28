using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Adapters;

/// <summary>A table, whose name follows the name of its schema when the database has several schemas.</summary>
public class TableItemAdapter : ListItemAdapter
{
    private bool _canAdd;

    public required ITable Table { get; set; }

    /// <summary>Id of the table in the diagrams.</summary>
    public required string Id { get; set; }

    /// <summary>Whether the table can be added to the perspective being created.</summary>
    public bool CanAdd
    {
        get => _canAdd;
        set
        {
            _canAdd = value;
            NotifyChange(nameof(CanAdd));
        }
    }
}
