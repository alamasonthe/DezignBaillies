using DezignBaillies.Contracts.Display;

namespace DezignBaillies.ViewModels.Workspace;

public class PerspectiveItemViewModel : ListItemViewModel
{
    public required IPerspective Perspective { get; set; }

    public int TableCount => Perspective.Tables.Count;
}
