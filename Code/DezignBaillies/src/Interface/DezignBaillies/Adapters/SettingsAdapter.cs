using System.Globalization;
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

    /// <summary>A missing or invalid value keeps the default one.</summary>
    public async Task LoadPanelsAsync(PanelsAdapter panels)
    {
        foreach (var panel in new[] { panels.Tables, panels.Sql })
        {
            if (int.TryParse(await service.GetSetting(GetWidthKey(panel)), CultureInfo.InvariantCulture, out var width))
                panel.Width = Math.Max(width, panel.SmallestWidth);
            if (bool.TryParse(await service.GetSetting(GetOpenKey(panel)), out var isOpen))
                panel.IsOpen = isOpen;
        }
    }

    public async Task SavePanelsAsync(PanelsAdapter panels)
    {
        foreach (var panel in new[] { panels.Tables, panels.Sql })
        {
            await service.SaveSetting(GetWidthKey(panel), ((int)panel.Width).ToString(CultureInfo.InvariantCulture));
            await service.SaveSetting(GetOpenKey(panel), panel.IsOpen ? "true" : "false");
        }
    }

    private static string GetWidthKey(PanelAdapter panel) => $"{panel.Name}Width";

    private static string GetOpenKey(PanelAdapter panel) => $"{panel.Name}Open";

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
