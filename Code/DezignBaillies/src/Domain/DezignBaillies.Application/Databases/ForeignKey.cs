using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class ForeignKey : IForeignKey
{
    public required string Name { get; set; }
    public bool? IsNameGenerated { get; set; }
    public required ITable ReferencedTable { get; set; }
    public IList<(IColumn SourceColumn, IColumn ReferencedColumn)> ColumnPairs { get; set; } = [];
    public ReferentialActionEnum? DeleteAction { get; set; }
    public ReferentialActionEnum? UpdateAction { get; set; }
    public IList<ISpecificProperty> SpecificProperties { get; set; } = [];
}
