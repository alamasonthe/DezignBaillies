namespace DezignBaillies.Contracts.Persistence;

public interface IApplicationStorage
{
    /// <summary>Prepares the place where the application saves its data: creates it, or updates it for this version.</summary>
    /// <returns>The reason why it cannot be used, or null when it is ready.</returns>
    Task<string?> PrepareAsync();
}
