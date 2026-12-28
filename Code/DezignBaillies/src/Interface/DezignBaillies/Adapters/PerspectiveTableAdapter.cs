namespace DezignBaillies.Adapters;

/// <summary>A table of the perspective that the user edits. It may no longer exist in the database.</summary>
public class PerspectiveTableAdapter : ListItemAdapter
{
    public required string SchemaName { get; set; }
    public required string TableName { get; set; }

    /// <summary>The table of the database, or null when it no longer exists.</summary>
    public TableItemAdapter? Table { get; set; }

    public bool IsMissing => Table is null;
}
