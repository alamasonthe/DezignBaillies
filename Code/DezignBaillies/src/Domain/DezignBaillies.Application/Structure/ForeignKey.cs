using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class ForeignKey : IForeignKey
{
    public required string? Name { get; set; }
    public required ITable ReferencedTable { get; set; }
    public IList<(IColumn ReferencingColumn, IColumn ReferencedColumn)> ColumnPairs { get; set; } = [];
    public ReferentialActionEnum? DeleteRule { get; set; }
    public ReferentialActionEnum? UpdateRule { get; set; }
    public IList<ISpecificDatabaseObjectProperty> SpecificDatabaseObjectProperties { get; set; } = [];
}
