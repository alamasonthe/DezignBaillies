namespace DezignBaillies.ViewModels.Workspace;

/// <summary>A table of the perspective that the user edits. This database may not have it.</summary>
public class PerspectiveTableViewModel : ListItemViewModel
{
    public required string? SchemaName { get; set; }
    public required string TableName { get; set; }

    /// <summary>The table of the database, or null when it does not exist there.</summary>
    public TableItemViewModel? Table { get; set; }

    public bool IsMissing => Table is null;
}
