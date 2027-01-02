using System.Globalization;
using System.IO;
using DesignSystem.Themes;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Persistence;
using DezignBaillies.Dtos;
using DezignBaillies.Theming.Services;

namespace DezignBaillies.Services;

public class UserPreferencesService(ISettingsRepository repository, IPathService paths, IContributionCatalog? catalog = null)
{
    private static string ThemeKey { get; set; } = "Theme";
    private static string DatabasePathKey { get; set; } = "DatabasePath";
    private static string DiagramEngineKey { get; set; } = "DiagramEngine";

    internal static bool IsStorageError(Exception error) =>
        error is IOException or UnauthorizedAccessException or System.Text.Json.JsonException;

    public async Task<EditedPreferenceDto> LoadThemeAsync()
    {
        var name = await repository.GetSetting(ThemeKey) ?? ThemeService.CurrentTheme;
        var theme = ThemeCatalog.Resolve(name);
        return new EditedPreferenceDto { Key = ThemeKey, InitialValue = theme.Name, Value = theme.Name };
    }

    public IDictionary<string, string> GetDiagramEngines()
    {
        var engines = new Dictionary<string, string>(StringComparer.Ordinal);
        if (catalog is null)
            return engines;

        var formats = catalog.DiagramViewers.Values.Select(entry => entry.Contribution.DiagramFormat).ToHashSet(StringComparer.Ordinal);
        foreach (var generator in catalog.DiagramGenerators.Values.Select(entry => entry.Contribution)
                     .OrderBy(info => info.Label, StringComparer.Ordinal))
        {
            if (generator.DiagramFormat is { Length: > 0 } format && formats.Contains(format))
                engines.TryAdd(format, generator.Label);
        }
        return engines;
    }

    public async Task<EditedPreferenceDto> LoadDiagramEngineAsync()
    {
        var format = await repository.GetSetting(DiagramEngineKey) ?? string.Empty;
        return new EditedPreferenceDto { Key = DiagramEngineKey, InitialValue = format, Value = format };
    }

    public async Task<EditedPreferenceDto> LoadDatabasePathAsync()
    {
        var path = (await repository.GetSetting(DatabasePathKey) ?? string.Empty).Trim();
        return new EditedPreferenceDto { Key = DatabasePathKey, InitialValue = path, Value = path };
    }

    /// <returns>The folder of the database of the application, or null when it does not exist.</returns>
    public string? FindDatabaseFolder(string path)
    {
        var folder = Path.GetDirectoryName(Environment.ExpandEnvironmentVariables(path.Trim()));
        return folder is not null && paths.FolderExists(folder) ? folder : null;
    }

    /// <summary>Whether it is the full path of a file, in a folder that exists.</summary>
    public bool IsValidDatabasePath(string value)
    {
        var path = Environment.ExpandEnvironmentVariables(value);
        var fileName = Path.GetFileName(path);
        return Path.IsPathFullyQualified(path) && fileName.Length > 0 &&
               fileName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
               !paths.FolderExists(path) && FindDatabaseFolder(path) is not null;
    }

    public Task<bool> SaveThemeAsync(string name) => repository.SaveSetting(ThemeKey, name);

    /// <summary>Reads the saved values into these panels. A missing or invalid value keeps the present one.</summary>
    public async Task LoadPanelsAsync(IList<PanelPreferenceDto> panels)
    {
        foreach (var panel in panels)
        {
            if (int.TryParse(await repository.GetSetting(GetWidthKey(panel)), CultureInfo.InvariantCulture, out var width))
                panel.Width = width;
            if (bool.TryParse(await repository.GetSetting(GetOpenKey(panel)), out var isOpen))
                panel.IsOpen = isOpen;
        }
    }

    public async Task SavePanelsAsync(IList<PanelPreferenceDto> panels)
    {
        foreach (var panel in panels)
        {
            await repository.SaveSetting(GetWidthKey(panel), panel.Width.ToString(CultureInfo.InvariantCulture));
            await repository.SaveSetting(GetOpenKey(panel), panel.IsOpen ? "true" : "false");
        }
    }

    private static string GetWidthKey(PanelPreferenceDto panel) => $"{panel.Name}Width";

    private static string GetOpenKey(PanelPreferenceDto panel) => $"{panel.Name}Open";

    public async Task<EditedPreferenceDto?> SaveChangesAsync(IList<EditedPreferenceDto> preferences)
    {
        foreach (var preference in preferences.Where(item => item.Value != item.InitialValue))
        {
            if (!await repository.SaveSetting(preference.Key, preference.Value))
                return preference;

            preference.InitialValue = preference.Value;
            if (preference.Key == ThemeKey)
                ThemeService.ApplyTheme(preference.Value);
        }

        return null;
    }
}
