namespace DezignBaillies.Contracts.Interfaces;

public interface IPrimaryKey
{
    string? Name { get; set; }

    /// <summary>Columns in primary key order.</summary>
    IList<IColumn> Columns { get; set; }
}
