using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Adapters;

/// <summary>A view of the database, with the tables that it uses, even through other views.</summary>
public class ViewItemAdapter : AddableItemAdapter
{
    public required IView View { get; set; }

    /// <summary>Null when the tables are not known.</summary>
    public IList<TableItemAdapter>? Tables { get; set; }

    /// <summary>Whether the view has something to show in a diagram.</summary>
    public bool HasTables => Tables?.Count > 0;

    /// <summary>Why the view cannot be shown, or null.</summary>
    public string? Notice => Tables switch
    {
        null when View.DependenciesError is { } error => $"The tables used by this view cannot be read. {error}",
        null => "The tables used by this view are not known. Select Analyze to read them.",
        [] => "This view uses no table of this database.",
        _ => null
    };
}
