namespace DezignBaillies.Contracts.Databases;

/// <summary>Rules for the unique name of a database.</summary>
public interface IDatabaseNaming
{
    /// <summary>Present name of the database whose connection is edited, or null for a new database.</summary>
    string? CurrentName { get; set; }

    /// <summary>Returns the first free name: the given name, then the same name followed by -2, -3 and so on.</summary>
    string Propose(string baseName);

    /// <returns>The reason why the name is refused, or null when it can be used.</returns>
    string? GetError(string name);
}
