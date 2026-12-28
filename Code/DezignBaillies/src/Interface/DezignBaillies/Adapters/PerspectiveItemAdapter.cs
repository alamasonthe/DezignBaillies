using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Adapters;

public class PerspectiveItemAdapter : ListItemAdapter
{
    public required IPerspective Perspective { get; set; }
}
