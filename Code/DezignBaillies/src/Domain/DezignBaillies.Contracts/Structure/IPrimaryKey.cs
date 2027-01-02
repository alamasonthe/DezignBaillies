namespace DezignBaillies.Contracts.Structure;

public interface IPrimaryKey : IConstraint
{
    /// <summary>Columns in primary key order.</summary>
    public IList<IColumn> Columns { get; set; }
}
