namespace DezignBaillies.Contracts.Structure;

public interface ICheckConstraint : ISpecificDetails
{
    /// <summary>Null when the database does not give it.</summary>
    string? Name { get; set; }

    /// <summary>The database chose the name. Null when it does not tell.</summary>
    bool? IsNameGenerated { get; set; }

    /// <summary>The condition, often rewritten by the database, or null when it cannot be read.</summary>
    string? Expression { get; set; }
}
