using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class ForeignKey : IForeignKey
{
    public required string Name { get; set; }
    public required ITable ReferencedTable { get; set; }
    public IList<(IColumn SourceColumn, IColumn ReferencedColumn)> ColumnPairs { get; set; } = [];
}
