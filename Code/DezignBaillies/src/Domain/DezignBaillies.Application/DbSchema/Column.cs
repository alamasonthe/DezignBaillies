using DezignBaillies.Contracts.DbSchema;

namespace DezignBaillies.Application.DbSchema;

public class Column : IColumn
{
    public required string Name { get; set; }
    public required string DataType { get; set; }
    public bool IsNullable { get; set; }
}
