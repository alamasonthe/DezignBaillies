using System.Text.Json;

namespace SQLite;

public static class ConnectionSettingsExtensions
{
    public static string ToJson(this ConnectionSettings settings)
    {
        return JsonSerializer.Serialize(settings);
    }

    /// <summary>Returns the name from which the name of the database is proposed.</summary>
    public static string GetBaseName(this ConnectionSettings settings)
    {
        return Path.GetFileNameWithoutExtension(settings.DatabaseFilePath);
    }

    public static ConnectionSettings ToConnectionSettings(this string json)
    {
        return JsonSerializer.Deserialize<ConnectionSettings>(json)
            ?? throw new JsonException("Invalid SQLite connection settings.");
    }
}
