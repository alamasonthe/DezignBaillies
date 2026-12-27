namespace DezignBaillies.Contracts.Contributions;

/// <summary>Page of a module where the user names a database and enters its connection settings.</summary>
public interface IConnectionPage
{
    string GetDatabaseName();

    /// <summary>Returns the settings currently entered in the page.</summary>
    string GetConnectionSettingsJson();
}
