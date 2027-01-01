using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.ViewModels.Workspace;

/// <summary>A table, whose name follows the name of its schema when the database has several schemas.</summary>
public class TableItemViewModel : AddableItemViewModel
{
    public required ITable Table { get; set; }

    /// <summary>Id of the table in the diagrams.</summary>
    public required string Id { get; set; }

    /// <summary>Number of views, stored procedures and functions that use this table, directly or not.</summary>
    public int UserCount { get; set; }

    /// <summary>The place of this number is given to the add button while a perspective is edited.</summary>
    public bool IsUserCountShown => UserCount > 0 && !CanToggle;

    public string UsersText => $"Used by {UserCount} {(UserCount == 1 ? "object" : "objects")}";
}
