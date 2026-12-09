namespace DezignBaillies.Contracts.Interfaces;

public interface IForeignKey
{
    string Name { get; set; }
    ITable ReferencedTable { get; set; }

    /// <summary>Column pairs in constraint order. Source columns belong to the owning table.</summary>
    IList<(IColumn SourceColumn, IColumn ReferencedColumn)> ColumnPairs { get; set; }
}
