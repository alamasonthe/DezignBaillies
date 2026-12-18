using DezignBaillies.Contracts.DbSchema;

namespace DezignBaillies.Application.DbSchema;

public class PrimaryKey : IPrimaryKey
{
    public string? Name { get; set; }
    public IList<IColumn> Columns { get; set; } = [];
}
