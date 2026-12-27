namespace DezignBaillies.Contracts.Databases;

/// <summary>Rules for the unique name of a new database.</summary>
public interface IDatabaseNaming
{
    /// <summary>Returns the first free name: the given name, then the same name followed by -2, -3 and so on.</summary>
    string Propose(string baseName);

    /// <returns>The reason why the name is refused, or null when it can be used.</returns>
    string? GetError(string name);
}
