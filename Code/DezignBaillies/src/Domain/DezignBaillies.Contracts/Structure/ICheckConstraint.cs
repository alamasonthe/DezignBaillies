namespace DezignBaillies.Contracts.Structure;

public interface ICheckConstraint : ISpecificDetails
{
    /// <summary>Null when the database does not give it.</summary>
    string? Name { get; set; }

    /// <summary>The database chose the name. Null when it does not tell.</summary>
    bool? IsNameGenerated { get; set; }

    /// <summary>The condition alone, without the parentheses around it, or null when it cannot be read. The database often rewrites it.</summary>
    string? Expression { get; set; }
}
