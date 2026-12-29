namespace DezignBaillies.Contracts.Databases;

public interface IPrimaryKey : ISpecificDetails
{
    public string? Name { get; set; }

    /// <summary>The database chose the name. Null when it does not tell.</summary>
    public bool? IsNameGenerated { get; set; }

    /// <summary>Columns in primary key order.</summary>
    public IList<IColumn> Columns { get; set; }
}
