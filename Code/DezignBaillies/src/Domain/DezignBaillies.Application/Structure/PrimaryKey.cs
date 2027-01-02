using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class PrimaryKey : IPrimaryKey
{
    public string? Name { get; set; }
    public IList<IColumn> Columns { get; set; } = [];
    public IList<ISpecificDatabaseObjectProperty> SpecificDatabaseObjectProperties { get; set; } = [];
}
