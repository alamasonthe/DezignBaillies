using DesignSystem.Themes;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Dtos;
using DezignBaillies.Theming.Services;

namespace DezignBaillies.Adapters;

public class SettingsAdapter(ISettingsService service)
{
    private static string ThemeKey { get; set; } = "Theme";
    private static string DatabasePathKey { get; set; } = "DatabasePath";

    internal static bool IsStorageError(Exception error) =>
        error is System.IO.IOException or UnauthorizedAccessException or System.Text.Json.JsonException;

    public async Task<Setting> LoadThemeAsync()
    {
        var name = await service.GetSetting(ThemeKey) ?? ThemeService.CurrentTheme;
        var theme = ThemeCatalog.Resolve(name);
        return new Setting { Key = ThemeKey, InitialValue = theme.Name, Value = theme.Name };
    }

    public async Task<Setting> LoadDatabasePathAsync()
    {
        var path = (await service.GetSetting(DatabasePathKey) ?? string.Empty).Trim();
        return new Setting { Key = DatabasePathKey, InitialValue = path, Value = path };
    }

    public Task<bool> SaveThemeAsync(string name) => service.SaveSetting(ThemeKey, name);

    public async Task<Setting?> SaveChangesAsync(IList<Setting> settings)
    {
        foreach (var setting in settings.Where(item => item.Value != item.InitialValue))
        {
            if (!await service.SaveSetting(setting.Key, setting.Value))
                return setting;

            setting.InitialValue = setting.Value;
            if (setting.Key == ThemeKey)
                ThemeService.ApplyTheme(setting.Value);
        }

        return null;
    }
}
