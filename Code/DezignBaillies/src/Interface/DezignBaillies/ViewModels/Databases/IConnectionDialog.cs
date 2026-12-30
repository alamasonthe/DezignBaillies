using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.ViewModels.Databases;

/// <summary>Shows the connection page of a module, with the display settings that the application adds. The views implement it.</summary>
public interface IConnectionDialog
{
    /// <returns>Whether the user connects. Cancel, Close and a click outside the dialog all return false.</returns>
    bool Show(string title, IConnectionPage page, DisplaySettingsViewModel display);
}
