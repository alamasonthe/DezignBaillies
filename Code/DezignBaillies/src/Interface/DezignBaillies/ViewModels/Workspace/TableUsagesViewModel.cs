namespace DezignBaillies.ViewModels.Workspace;

/// <summary>What uses a table. This list takes the place of the tables until the user goes back.</summary>
public class TableUsagesViewModel
{
    public required TableItemViewModel Table { get; set; }

    public string Title => $"Used by {Table.Name}";

    /// <summary>The title of each group, which is a text, followed by its TableUsageViewModel items.</summary>
    public IList<object> Rows { get; set; } = [];
}
