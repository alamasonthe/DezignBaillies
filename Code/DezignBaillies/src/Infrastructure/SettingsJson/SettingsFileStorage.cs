namespace SettingsJson;

internal class SettingsFileStorage
{
    internal string SettingsFilePath { get; set; }

    internal SettingsFileStorage(string applicationName, string? customPath)
    {
        SettingsFilePath = string.IsNullOrWhiteSpace(customPath)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                applicationName, "settings.json")
            : customPath;
    }

    internal static Task<string?> ReadDefaultsAsync()
    {
        return ReadAsync(Path.Combine(AppContext.BaseDirectory, "settings.json"));
    }

    internal Task<string?> ReadCustomAsync()
    {
        return ReadAsync(SettingsFilePath);
    }

    private static async Task<string?> ReadAsync(string path)
    {
        return File.Exists(path) ? await File.ReadAllTextAsync(path) : null;
    }

    internal async Task WriteCustomAsync(string content)
    {
        var directory = Path.GetDirectoryName(SettingsFilePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await File.WriteAllTextAsync(SettingsFilePath, content);
    }
}
