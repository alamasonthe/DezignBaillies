using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Adapters;

/// <summary>A view or a stored procedure of the database, with the tables that it uses, even through other ones.</summary>
public class DependentItemAdapter : AddableItemAdapter
{
    public required IDependentObject Source { get; set; }

    /// <summary>Null when the tables are not known.</summary>
    public IList<TableItemAdapter>? Tables { get; set; }

    /// <summary>Whether the object has something to show in a diagram.</summary>
    public bool HasTables => Tables?.Count > 0;

    /// <summary>What the user calls this object.</summary>
    public string Kind => Source is IView ? "view" : "procedure";

    /// <summary>Why the object cannot be shown, or null.</summary>
    public string? Notice => Tables switch
    {
        null when Source.DependenciesError is { } error => $"The tables used by this {Kind} cannot be read. {error}",
        null => $"The tables used by this {Kind} are not known. Select Analyze to read them.",
        [] when Source is IView => "This view uses no table of this database.",
        // A database does not know the SQL text that a procedure builds.
        [] => "No table of this database was found for this procedure. SQL text built while it runs is not analyzed.",
        _ => null
    };
}
