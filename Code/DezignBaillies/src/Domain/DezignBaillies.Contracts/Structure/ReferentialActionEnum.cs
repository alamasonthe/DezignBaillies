namespace DezignBaillies.Contracts.Structure;

/// <summary>What happens to a row when the row that it references is deleted or updated.</summary>
public enum ReferentialActionEnum
{
    NoAction,

    /// <summary>Like NoAction, but checked at once, even when the constraint is deferred. SQL Server does not have it.</summary>
    Restrict,
    Cascade,
    SetNull,
    SetDefault
}
