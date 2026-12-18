using DezignBaillies.Contracts.DbSchema;

namespace DezignBaillies.Application.DbSchema;

public class ForeignKey : IForeignKey
{
    public required string Name { get; set; }
    public required ITable ReferencedTable { get; set; }
    public IList<(IColumn SourceColumn, IColumn ReferencedColumn)> ColumnPairs { get; set; } = [];
}
