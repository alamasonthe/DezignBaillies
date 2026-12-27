using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Adapters;

public class DatabaseItemAdapter
{
    public required IDatabase Database { get; set; }
    public required string Name { get; set; }
    public required string Source { get; set; }
    public required string Analysis { get; set; }
    public bool IsAnalyzed { get; set; }
}
