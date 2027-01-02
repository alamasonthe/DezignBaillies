namespace DezignBaillies.Contracts.Structure;

public interface ICheckConstraint : IConstraint
{
    /// <summary>The condition alone, without the parentheses around it, or null when it cannot be read. The database often rewrites it.</summary>
    string? CheckClause { get; set; }
}
