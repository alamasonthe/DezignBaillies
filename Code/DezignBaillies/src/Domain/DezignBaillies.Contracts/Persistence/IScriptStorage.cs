namespace DezignBaillies.Contracts.Persistence;

public interface IScriptStorage
{
    /// <summary>Writes a SQL script in a file. When the writing fails, an existing file stays unchanged.</summary>
    Task SaveAsync(string path, string script);
}
