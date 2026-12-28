using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Adapters;

/// <summary>A table, whose name follows the name of its schema when the database has several schemas.</summary>
public class TableItemAdapter : AddableItemAdapter
{
    public required ITable Table { get; set; }

    /// <summary>Id of the table in the diagrams.</summary>
    public required string Id { get; set; }
}
