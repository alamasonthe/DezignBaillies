namespace DezignBaillies.Contracts.Contributions;

/// <summary>Page of a module where the user edits the settings of one connection.</summary>
public interface IConnectionPage
{
    /// <summary>Returns the settings currently entered in the page.</summary>
    string GetConnectionSettingsJson();
}
