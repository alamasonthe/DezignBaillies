namespace DezignBaillies.Contracts.Databases;

/// <summary>An object of the database whose SQL text uses tables or other objects, for example a view.</summary>
public interface IDependentObject
{
    string SchemaName { get; set; }
    string Name { get; set; }

    /// <summary>SQL text of the object, or null when it cannot be read.</summary>
    string? Definition { get; set; }

    /// <summary>What the object uses directly, or null when it is not known.</summary>
    IDependencies? Dependencies { get; set; }

    /// <summary>Why the last analysis could not read the dependencies, or null when it read them or did not try yet.</summary>
    string? DependenciesError { get; set; }
}
