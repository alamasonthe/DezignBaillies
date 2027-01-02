using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.ViewModels.Workspace;

/// <summary>A view, a stored procedure or a function of the database, with the tables that it uses, even through other ones.</summary>
public class DependentItemViewModel : AddableItemViewModel
{
    public required IDependentObject Source { get; set; }

    /// <summary>Why some saved SQL texts of the database cannot be read, or null.</summary>
    public string? TextsError { get; set; }

    /// <summary>Null when the tables are not known.</summary>
    public IList<TableItemViewModel>? Tables { get; set; }

    /// <summary>Whether the object has something to show in a diagram.</summary>
    public bool HasTables => Tables?.Count > 0;

    public string SqlTitle => $"SQL of the {Kind} {Name}";

    public string SqlText => Source.Definition ?? "";

    /// <summary>Why no SQL text is shown, or null.</summary>
    public string? SqlNotice => Source.Definition is null ? $"The SQL text of this {Kind} cannot be read. {TextsError}".TrimEnd() : null;

    /// <summary>Only a view has rows.</summary>
    public bool HasData => Source is IView;

    /// <summary>What the user calls this object.</summary>
    public string Kind => Source switch
    {
        IView => "view",
        IFunction => "function",
        _ => "procedure"
    };

    /// <summary>Why the object has no diagram, or null.</summary>
    public string? Notice => Tables switch
    {
        null when Source.DependenciesError is { } error => $"The tables used by this {Kind} cannot be read. {error}",
        null => $"The tables used by this {Kind} are not known. Select Structure to read them.",
        [] when Source is IView => "This view uses no table of this database.",
        [] => $"No table of this database was found for this {Kind}.",
        _ => null
    };
}
