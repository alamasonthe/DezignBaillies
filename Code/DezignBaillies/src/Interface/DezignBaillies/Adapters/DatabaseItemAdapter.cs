using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Adapters;

public class DatabaseItemAdapter
{
    public required IDatabase Database { get; set; }
    public required string Name { get; set; }

    /// <summary>Type of the database and result of its last analysis.</summary>
    public required string Details { get; set; }
    public bool IsAnalyzed { get; set; }

    /// <summary>Whether the user is working on this database.</summary>
    public bool IsOpen { get; set; }

    /// <summary>For the screen readers.</summary>
    public string Status => IsOpen ? "Open now" : "";

    /// <summary>Read by the screen readers in a list of choices.</summary>
    public override string ToString() => Name;
}
