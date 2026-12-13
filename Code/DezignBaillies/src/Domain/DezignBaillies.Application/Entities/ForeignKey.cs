using DezignBaillies.Contracts.Interfaces;

namespace DezignBaillies.Application.Entities;

public class ForeignKey : IForeignKey
{
    public required string Name { get; set; }
    public required ITable ReferencedTable { get; set; }
    public IList<(IColumn SourceColumn, IColumn ReferencedColumn)> ColumnPairs { get; set; } = [];
}
