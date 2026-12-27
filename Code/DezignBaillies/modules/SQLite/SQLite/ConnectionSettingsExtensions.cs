using System.Text.Json;

namespace SQLite;

public static class ConnectionSettingsExtensions
{
    public static string ToJson(this ConnectionSettings settings)
    {
        return JsonSerializer.Serialize(settings);
    }

    public static ConnectionSettings ToConnectionSettings(this string json)
    {
        return JsonSerializer.Deserialize<ConnectionSettings>(json)
            ?? throw new JsonException("Invalid SQLite connection settings.");
    }
}
