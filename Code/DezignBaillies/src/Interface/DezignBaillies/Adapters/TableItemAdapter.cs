using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Adapters;

/// <summary>A table, whose name follows the name of its schema when the database has several schemas.</summary>
public class TableItemAdapter : AddableItemAdapter
{
    public required ITable Table { get; set; }

    /// <summary>Id of the table in the diagrams.</summary>
    public required string Id { get; set; }

    /// <summary>Number of views, stored procedures and functions that use this table, directly or not.</summary>
    public int UserCount { get; set; }

    public string UsersText => $"Used by {UserCount} {(UserCount == 1 ? "object" : "objects")}";
}
