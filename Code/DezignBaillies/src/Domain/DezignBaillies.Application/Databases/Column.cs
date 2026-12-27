using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class Column : IColumn
{
    public required string Name { get; set; }
    public required string DataType { get; set; }
    public bool IsNullable { get; set; }
}
