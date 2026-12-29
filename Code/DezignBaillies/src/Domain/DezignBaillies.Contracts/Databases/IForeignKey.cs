namespace DezignBaillies.Contracts.Databases;

public interface IForeignKey : ISpecificDetails
{
    public string Name { get; set; }

    /// <summary>The database chose the name. Null when it does not tell.</summary>
    public bool? IsNameGenerated { get; set; }

    public ITable ReferencedTable { get; set; }

    /// <summary>Column pairs in constraint order. Source columns belong to the owning table.</summary>
    IList<(IColumn SourceColumn, IColumn ReferencedColumn)> ColumnPairs { get; set; }

    /// <summary>Null when it was not read.</summary>
    ReferentialActionEnum? DeleteAction { get; set; }

    /// <summary>Null when it was not read.</summary>
    ReferentialActionEnum? UpdateAction { get; set; }
}
