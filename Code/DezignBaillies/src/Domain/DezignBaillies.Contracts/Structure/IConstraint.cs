namespace DezignBaillies.Contracts.Structure;

/// <summary>A restriction on the values that a table accepts.</summary>
public interface IConstraint : ISpecificDetails
{
    /// <summary>Null when the database does not give it.</summary>
    string? Name { get; set; }
}
