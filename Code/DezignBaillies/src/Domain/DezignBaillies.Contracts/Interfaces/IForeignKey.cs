namespace DezignBaillies.Contracts.Interfaces;

public interface IForeignKey
{
    public string Name { get; set; }
    public ITable ReferencedTable { get; set; }

    /// <summary>Column pairs in constraint order. Source columns belong to the owning table.</summary>
    IList<(IColumn SourceColumn, IColumn ReferencedColumn)> ColumnPairs { get; set; }
}
