using System.Windows;
using System.Windows.Interop;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Structure;
using SqlServer;

namespace SqlServerWPF;

// Entry point of the module for WPF applications: adds the pages to the analysis.
public class DatabaseAnalysis : IDatabaseAnalysis
{
    private IDatabaseAnalysis _analysis;

    public DatabaseAnalysis(IEntityFactory factory, ILogger logger)
    {
        _analysis = new SqlServer.DatabaseAnalysis(factory, logger);
        EntraSignIn.SetWindow(GetActiveWindowHandle);
    }

    public string CreateConnectionSettings() => _analysis.CreateConnectionSettings();

    public Task<(bool Success, string? ErrorMessage)> TryConnectionAsync(string connectionSettingsJson) =>
        _analysis.TryConnectionAsync(connectionSettingsJson);

    public Task<IDatabaseStructure> ExtractStructureAsync(string connectionSettingsJson) =>
        _analysis.ExtractStructureAsync(connectionSettingsJson);

    public IConnectionPage? GetConnectionPage(string connectionSettingsJson, IDatabaseNaming naming)
    {
        // The driver does a part of its work synchronously, which would freeze the page.
        return new Connection(connectionSettingsJson.ToConnectionSettings(), naming,
            json => Task.Run(() => TryConnectionAsync(json)),
            json => Task.Run(() => ServerConnection.GetDatabaseNamesAsync(json)));
    }

    public object? GetSettingsPage(string settingsJson) => null;

    // Called by the driver from another thread.
    private static nint GetActiveWindowHandle() => Application.Current.Dispatcher.Invoke(() =>
    {
        var window = Application.Current.Windows.OfType<Window>().FirstOrDefault(window => window.IsActive)
            ?? Application.Current.MainWindow;
        return new WindowInteropHelper(window).Handle;
    });
}
