using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.ViewModels.Workspace;

public class PerspectiveItemViewModel : ListItemViewModel
{
    public required IPerspective Perspective { get; set; }
}
