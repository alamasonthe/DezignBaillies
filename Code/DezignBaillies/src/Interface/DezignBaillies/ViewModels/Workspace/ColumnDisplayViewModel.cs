using DezignBaillies.Contracts.Diagrams;

namespace DezignBaillies.ViewModels.Workspace;

/// <summary>One choice of the columns that the tables of a diagram show.</summary>
public class ColumnDisplayViewModel : ListItemViewModel
{
    public required DiagramColumnDisplayEnum Display { get; set; }
    public required string IconName { get; set; }

    /// <summary>Whether this choice has a meaning for the present diagram.</summary>
    public bool IsAvailable
    {
        get;
        set
        {
            field = value;
            NotifyChange(nameof(IsAvailable));
        }
    } = true;
}
