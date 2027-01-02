namespace DezignBaillies.Contracts.Structure;

/// <summary>
/// A rule of the table. A unique index is not one: only an index can have a condition or an expression, and they are created differently.
/// </summary>
public interface IUniqueConstraint : IConstraint
{
    /// <summary>Columns in the order of the constraint.</summary>
    IList<IColumn> Columns { get; set; }
}
