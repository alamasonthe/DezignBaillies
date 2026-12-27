using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using SQLite;

namespace SQLiteWPF;

// Entry point of the module for WPF applications: adds the pages to the analysis.
public class DatabaseAnalysis : IDatabaseAnalysis
{
    private IDatabaseAnalysis _analysis;

    public DatabaseAnalysis(IEntityFactory factory)
    {
        _analysis = new SQLite.DatabaseAnalysis(factory);
    }

    public string CreateConnectionSettings() => _analysis.CreateConnectionSettings();

    public Task<(bool Success, string? ErrorMessage)> TryConnectionAsync(string connectionSettingsJson) =>
        _analysis.TryConnectionAsync(connectionSettingsJson);

    public string ProposeName(string connectionSettingsJson) => _analysis.ProposeName(connectionSettingsJson);

    public Task<IDatabaseStructure> ExtractStructureAsync(string connectionSettingsJson) =>
        _analysis.ExtractStructureAsync(connectionSettingsJson);

    public IConnectionPage? GetConnectionPage(string connectionSettingsJson)
    {
        // SQLite opens files synchronously, so a slow drive would freeze the page.
        return new Connection(connectionSettingsJson.ToConnectionSettings(),
            json => Task.Run(() => TryConnectionAsync(json)));
    }

    public object? GetSettingsPage(string settingsJson) => null;
}
