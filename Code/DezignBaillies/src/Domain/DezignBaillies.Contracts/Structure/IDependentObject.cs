namespace DezignBaillies.Contracts.Structure;

/// <summary>An object of the database whose SQL text uses tables or other objects, for example a view.</summary>
public interface IDependentObject
{
    /// <summary>Text that precedes the name to reach the object by SQL, for example "dbo". Null when the type of database has none.</summary>
    string? SchemaName { get; set; }

    string Name { get; set; }

    /// <summary>SQL text of the object, or null when it cannot be read.</summary>
    string? Definition { get; set; }

    /// <summary>What the object uses directly, or null when it is not known.</summary>
    IDependencies? Dependencies { get; set; }

    /// <summary>Why the last analysis could not read the dependencies, or null when it read them or did not try yet.</summary>
    string? DependenciesError { get; set; }
}
