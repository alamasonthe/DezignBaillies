using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Contracts.Diagrams;

/// <summary>An object of the database that uses a table.</summary>
public interface ITableUser
{
    IDependentObject Source { get; set; }

    /// <summary>The object that the source uses to reach the table, or null when the analysis gives the table itself.</summary>
    IDependentObject? Through { get; set; }
}
