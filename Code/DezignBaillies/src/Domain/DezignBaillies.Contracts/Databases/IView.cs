namespace DezignBaillies.Contracts.Databases;

public interface IView
{
    public string SchemaName { get; set; }
    public string Name { get; set; }

    /// <summary>Empty when the database cannot evaluate the view.</summary>
    public IList<IColumn> Columns { get; set; }

    /// <summary>SQL text of the view, or null when it cannot be read.</summary>
    public string? Definition { get; set; }
}
