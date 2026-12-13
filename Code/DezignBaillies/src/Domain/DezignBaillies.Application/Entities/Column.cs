using DezignBaillies.Contracts.Interfaces;

namespace DezignBaillies.Application.Entities;

public class Column : IColumn
{
    public required string Name { get; set; }
    public required string DataType { get; set; }
    public bool IsNullable { get; set; }
}
