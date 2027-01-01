using System.Text.Json;
using DezignBaillies.Contracts.Databases;

namespace ExportToFile.Connections.Json;

internal static class ConnectionAdapter
{
    internal static ConnectionDto CreateDto(IDatabase database)
    {
        var connection = database.ConnectionSettings;
        if (connection is null || string.IsNullOrWhiteSpace(connection.ContributionId)
            || string.IsNullOrWhiteSpace(connection.ConnectionSettingsJson))
            throw new InvalidDataException($"Connection settings for '{database.Name}' are unavailable.");

        JsonElement settings;
        try
        {
            settings = JsonSerializer.Deserialize<JsonElement>(connection.ConnectionSettingsJson);
        }
        catch (JsonException)
        {
            throw new InvalidDataException($"Connection settings for '{database.Name}' contain invalid JSON.");
        }

        if (settings.ValueKind == JsonValueKind.Null)
            throw new InvalidDataException($"Connection settings for '{database.Name}' are unavailable.");

        return new ConnectionDto
        {
            Name = database.Name,
            Description = database.Description,
            ContributionId = connection.ContributionId,
            Settings = settings
        };
    }
}
