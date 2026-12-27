namespace DezignBaillies.Contracts.Databases;

public interface IPrimaryKey
{
    public string? Name { get; set; }

    /// <summary>Columns in primary key order.</summary>
    public IList<IColumn> Columns { get; set; }
}
