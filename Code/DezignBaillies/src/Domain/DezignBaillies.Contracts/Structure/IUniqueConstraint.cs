namespace DezignBaillies.Contracts.Structure;

/// <summary>
/// A rule of the table. A unique index is not one: only an index can have a condition or an expression, and they are created differently.
/// </summary>
public interface IUniqueConstraint : ISpecificDetails
{
    /// <summary>Null when the database does not give it.</summary>
    string? Name { get; set; }

    /// <summary>The database chose the name. Null when it does not tell.</summary>
    bool? IsNameGenerated { get; set; }

    /// <summary>Columns in the order of the constraint.</summary>
    IList<IColumn> Columns { get; set; }
}
