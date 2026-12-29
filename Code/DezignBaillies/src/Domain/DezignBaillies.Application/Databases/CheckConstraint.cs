using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class CheckConstraint : ICheckConstraint
{
    public string? Name { get; set; }
    public bool? IsNameGenerated { get; set; }
    public string? Expression { get; set; }
    public IList<ISpecificProperty> SpecificProperties { get; set; } = [];
}
