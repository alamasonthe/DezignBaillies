namespace DezignBaillies.Contracts.Structure;

public interface IForeignKey : IConstraint
{
    public ITable ReferencedTable { get; set; }

    /// <summary>Column pairs in constraint order. Source columns belong to the owning table.</summary>
    IList<(IColumn ReferencingColumn, IColumn ReferencedColumn)> ColumnPairs { get; set; }

    /// <summary>Null when it was not read.</summary>
    ReferentialActionEnum? DeleteRule { get; set; }

    /// <summary>Null when it was not read.</summary>
    ReferentialActionEnum? UpdateRule { get; set; }
}
