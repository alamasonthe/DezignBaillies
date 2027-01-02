using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class CheckConstraint : ICheckConstraint
{
    public string? Name { get; set; }
    public string? CheckClause { get; set; }
    public IList<ISpecificDatabaseObjectProperty> SpecificDatabaseObjectProperties { get; set; } = [];
}
