using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class PrimaryKey : IPrimaryKey
{
    public string? Name { get; set; }
    public bool? IsNameGenerated { get; set; }
    public IList<IColumn> Columns { get; set; } = [];
    public IList<ISpecificProperty> SpecificProperties { get; set; } = [];
}
