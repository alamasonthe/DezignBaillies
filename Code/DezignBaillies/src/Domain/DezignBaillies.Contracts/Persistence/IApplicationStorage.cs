namespace DezignBaillies.Contracts.Persistence;

public interface IApplicationStorage
{
    /// <summary>Creates the application database, or applies the missing updates.</summary>
    /// <returns>The reason why the database cannot be used, or null when it is ready.</returns>
    Task<string?> PrepareAsync();
}
