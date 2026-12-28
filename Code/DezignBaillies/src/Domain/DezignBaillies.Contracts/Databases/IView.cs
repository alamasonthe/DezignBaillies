namespace DezignBaillies.Contracts.Databases;

public interface IView
{
    public string SchemaName { get; set; }
    public string Name { get; set; }

    /// <summary>Empty when the database cannot evaluate the view.</summary>
    public IList<IColumn> Columns { get; set; }

    /// <summary>SQL text of the view, or null when it cannot be read.</summary>
    public string? Definition { get; set; }

    /// <summary>Tables and views that the view uses, or null when they are not known.</summary>
    public IDependencies? Dependencies { get; set; }

    /// <summary>Why the last analysis could not read the dependencies, or null when it read them or did not try yet.</summary>
    public string? DependenciesError { get; set; }
}
