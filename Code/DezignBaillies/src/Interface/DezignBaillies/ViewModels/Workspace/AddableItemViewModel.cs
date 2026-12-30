namespace DezignBaillies.ViewModels.Workspace;

/// <summary>A row that the user can add to the perspective being edited.</summary>
public abstract class AddableItemViewModel : ListItemViewModel
{
    private bool _canAdd;
    private bool _isAdded;

    /// <summary>Whether the perspective being edited can receive this item.</summary>
    public bool CanAdd
    {
        get => _canAdd;
        set
        {
            _canAdd = value;
            NotifyChange(nameof(CanAdd));
        }
    }

    /// <summary>Whether this item entirely belongs to the perspective being edited.</summary>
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
