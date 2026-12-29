using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class UniqueConstraint : IUniqueConstraint
{
    public string? Name { get; set; }
    public bool? IsNameGenerated { get; set; }
    public IList<IColumn> Columns { get; set; } = [];
    public IList<ISpecificProperty> SpecificProperties { get; set; } = [];
}
