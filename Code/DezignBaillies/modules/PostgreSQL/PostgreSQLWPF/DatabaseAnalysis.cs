using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Structure;
using PostgreSQL;

namespace PostgreSQLWPF;

// Entry point of the module for WPF applications: adds the pages to the analysis.
public class DatabaseAnalysis : IDatabaseAnalysis
{
    private IDatabaseAnalysis _analysis;

    public DatabaseAnalysis(IEntityFactory factory, ILogger logger)
    {
        _analysis = new PostgreSQL.DatabaseAnalysis(factory, logger);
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
}
