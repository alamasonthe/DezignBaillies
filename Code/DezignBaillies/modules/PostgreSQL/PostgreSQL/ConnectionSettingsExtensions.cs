using System.Text.Json;
using System.Text.Json.Serialization;

namespace PostgreSQL;

public static class ConnectionSettingsExtensions
{
    private static JsonSerializerOptions JsonOptions { get; set; } = new()
    {
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) }
    };

    public static string ToJson(this ConnectionSettings settings)
    {
        return JsonSerializer.Serialize(settings, JsonOptions);
    }

    /// <summary>Returns the name from which the name of the database is proposed.</summary>
    public static string GetBaseName(this ConnectionSettings settings)
    {
        return settings.Database.Trim();
    }

    public static ConnectionSettings ToConnectionSettings(this string json)
    {
        try
        {
            return JsonSerializer.Deserialize<ConnectionSettings>(json, JsonOptions)
                ?? throw new InvalidOperationException("Invalid PostgreSQL connection settings.");
        }
        catch (JsonException)
        {
            // The original error is left out, because it could show a part of the settings.
            throw new InvalidOperationException("Invalid PostgreSQL connection settings.");
        }
    }
}
