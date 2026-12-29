using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class Column : IColumn
{
    public required string Name { get; set; }
    public required string DataType { get; set; }
    public bool IsNullable { get; set; }
    public string? DefaultExpression { get; set; }
    public bool IsComputed { get; set; }
    public string? ComputedExpression { get; set; }
    public bool IsAutoIncrement { get; set; }
    public IList<ISpecificProperty> SpecificProperties { get; set; } = [];
}
