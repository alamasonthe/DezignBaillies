using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class Column : IColumn
{
    public required string Name { get; set; }
    public required string DataType { get; set; }
    public bool IsNullable { get; set; }
    public string? ColumnDefault { get; set; }
    public bool IsGenerated { get; set; }
    public string? GenerationExpression { get; set; }
    public bool IsAutoIncrement { get; set; }
    public IList<ISpecificDatabaseObjectProperty> SpecificDatabaseObjectProperties { get; set; } = [];
}
