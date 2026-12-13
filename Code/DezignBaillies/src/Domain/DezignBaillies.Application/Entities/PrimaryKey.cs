using DezignBaillies.Contracts.Interfaces;

namespace DezignBaillies.Application.Entities;

public class PrimaryKey : IPrimaryKey
{
    public string? Name { get; set; }
    public IList<IColumn> Columns { get; set; } = [];
}
