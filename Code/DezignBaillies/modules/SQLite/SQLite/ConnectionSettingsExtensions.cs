using System.Text.Json;

namespace SQLite;

public static class ConnectionSettingsExtensions
{
    public static string ToJson(this ConnectionSettings settings)
    {
        return JsonSerializer.Serialize(settings);
    }
}
