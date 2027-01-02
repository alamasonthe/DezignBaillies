using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class Index : IIndex
{
    public required string Name { get; set; }
    public bool IsUnique { get; set; }
    public IList<IIndexColumn> Columns { get; set; } = [];
    public bool IsFiltered { get; set; }
    public string? FilterCondition { get; set; }
    public string? Definition { get; set; }
    public IList<ISpecificDatabaseObjectProperty> SpecificDatabaseObjectProperties { get; set; } = [];
}
