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
            NotifyChange("");
        }
    }

    /// <summary>Whether this item entirely belongs to the perspective being edited.</summary>
    public bool IsAdded
    {
        get => _isAdded;
        set
        {
            _isAdded = value;
            NotifyChange("");
        }
    }

    /// <summary>Whether the user can add this item, or remove it.</summary>
    public bool CanToggle => CanAdd || IsAdded;

    public string ToggleIconName => IsAdded ? "ic_fluent_checkmark_20_regular" : "ic_fluent_add_20_regular";

    public string ToggleText => IsAdded ? "In the perspective. Click to remove it." : "Add to the perspective";

    /// <summary>For the screen readers.</summary>
    public string ToggleDescription => IsAdded ? $"Remove {Name} from the perspective" : $"Add {Name} to the perspective";
}
