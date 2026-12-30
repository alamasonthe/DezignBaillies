using System.Globalization;
using DesignSystem.Themes;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Dtos;
using DezignBaillies.Theming.Services;
using DezignBaillies.ViewModels.Workspace;

namespace DezignBaillies.Services;

public class UserPreferencesService(ISettingsStorage storage)
{
    private static string ThemeKey { get; set; } = "Theme";
    private static string DatabasePathKey { get; set; } = "DatabasePath";

    internal static bool IsStorageError(Exception error) =>
        error is System.IO.IOException or UnauthorizedAccessException or System.Text.Json.JsonException;

    public async Task<EditedPreferenceDto> LoadThemeAsync()
    {
        var name = await storage.GetSetting(ThemeKey) ?? ThemeService.CurrentTheme;
        var theme = ThemeCatalog.Resolve(name);
        return new EditedPreferenceDto { Key = ThemeKey, InitialValue = theme.Name, Value = theme.Name };
    }

    public async Task<EditedPreferenceDto> LoadDatabasePathAsync()
    {
        var path = (await storage.GetSetting(DatabasePathKey) ?? string.Empty).Trim();
        return new EditedPreferenceDto { Key = DatabasePathKey, InitialValue = path, Value = path };
    }

    public Task<bool> SaveThemeAsync(string name) => storage.SaveSetting(ThemeKey, name);

    /// <summary>A missing or invalid value keeps the default one.</summary>
    public async Task LoadPanelsAsync(PanelsViewModel panels)
    {
        foreach (var panel in new[] { panels.Tables, panels.Sql })
        {
            if (int.TryParse(await storage.GetSetting(GetWidthKey(panel)), CultureInfo.InvariantCulture, out var width))
                panel.Width = Math.Max(width, panel.SmallestWidth);
            if (bool.TryParse(await storage.GetSetting(GetOpenKey(panel)), out var isOpen))
                panel.IsOpen = isOpen;
        }
    }

    public async Task SavePanelsAsync(PanelsViewModel panels)
    {
        foreach (var panel in new[] { panels.Tables, panels.Sql })
        {
            await storage.SaveSetting(GetWidthKey(panel), ((int)panel.Width).ToString(CultureInfo.InvariantCulture));
            await storage.SaveSetting(GetOpenKey(panel), panel.IsOpen ? "true" : "false");
        }
    }

    private static string GetWidthKey(PanelViewModel panel) => $"{panel.Name}Width";

    private static string GetOpenKey(PanelViewModel panel) => $"{panel.Name}Open";

    public async Task<EditedPreferenceDto?> SaveChangesAsync(IList<EditedPreferenceDto> preferences)
    {
        foreach (var preference in preferences.Where(item => item.Value != item.InitialValue))
        {
            if (!await storage.SaveSetting(preference.Key, preference.Value))
                return preference;

            preference.InitialValue = preference.Value;
            if (preference.Key == ThemeKey)
                ThemeService.ApplyTheme(preference.Value);
        }

        return null;
    }
}
