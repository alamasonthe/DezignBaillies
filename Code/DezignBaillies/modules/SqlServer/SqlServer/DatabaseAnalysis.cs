using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Structure;

namespace SqlServer;

public class DatabaseAnalysis : IDatabaseAnalysis
{
    private IEntityFactory _factory;
    private ILogger _logger;

    public DatabaseAnalysis(IEntityFactory factory, ILogger logger)
    {
        _factory = factory;
        _logger = logger;
    }

    // The pages belong to the entry point of each interface technology.
    public IConnectionPage? GetConnectionPage(string connectionSettingsJson, IDatabaseNaming naming) => null;

    public object? GetSettingsPage(string settingsJson) => null;

    public string CreateConnectionSettings() => new ConnectionSettings().ToJson();

    public async Task<(bool Success, string? ErrorMessage)> TryConnectionAsync(string connectionSettingsJson)
    {
        try
        {
            var settings = connectionSettingsJson.ToConnectionSettings();
            CheckDatabase(settings);
            await using var connection = await ServerConnection.OpenAsync(settings, settings.Database);
            return (true, null);
        }
        catch (Exception error) when (error is InvalidDataException or InvalidOperationException)
        {
            return (false, error.Message);
        }
    }

    public async Task<IDatabaseStructure> ExtractStructureAsync(string connectionSettingsJson)
    {
        var settings = connectionSettingsJson.ToConnectionSettings();
        CheckDatabase(settings);
        await using var connection = await ServerConnection.OpenAsync(settings, settings.Database);
        return await new StructureReader(connection, _factory, _logger).ReadAsync();
    }

    // Without a name, the server would silently open the default database of the login.
    internal static void CheckDatabase(ConnectionSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.Database))
            throw new InvalidDataException("Enter the database.");
    }
}
