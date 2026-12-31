using DezignBaillies.Services;
using DezignBaillies.ViewModels.Workspace;
using TestSupport;
using Xunit;

namespace Unit;

public class UserPreferencesServiceTests
{
    [Fact]
    public async Task SaveChangesSkipsUnchangedValuesAndKeepsSuccessfulWrites()
    {
        var storage = new SettingsStorageStub();
        var service = new UserPreferencesService(storage);
        var path = await service.LoadDatabasePathAsync();
        var theme = await service.LoadThemeAsync();
        Assert.Equal("Light", theme.Value);
        Assert.Null(await service.SaveChangesAsync([path, theme]));
        Assert.Empty(storage.Writes);

        path.Value = "new.db";
        theme.Value = "Dark";
        Assert.Same(theme, await service.SaveChangesAsync([path, theme]));
        Assert.Equal("new.db", path.InitialValue);
        Assert.Equal("Light", theme.InitialValue);
        Assert.Same(theme, await service.SaveChangesAsync([path, theme]));
        Assert.Equal(["DatabasePath", "Theme", "Theme"], storage.Writes);
    }

    [Fact]
    public async Task PanelsAreSavedAndAnInvalidValueKeepsTheDefault()
    {
        var storage = new SettingsStorageStub();
        var service = new UserPreferencesService(storage);
        var panels = new PanelsViewModel();
        await LoadAsync(service, panels);
        Assert.Equal((264, true, 300, true), (panels.Tables.Width, panels.Tables.IsOpen, panels.Sql.Width, panels.Sql.IsOpen));

        panels.Tables.Width = 312.6;
        panels.Sql.IsOpen = false;
        await service.SavePanelsAsync(panels.GetPreferences());
        Assert.Equal(["TablesPanelWidth=312", "TablesPanelOpen=true", "SqlPanelWidth=300", "SqlPanelOpen=false"],
            storage.Values.Select(item => $"{item.Key}={item.Value}"));

        storage.Values["SqlPanelWidth"] = "3";
        panels = new PanelsViewModel();
        await LoadAsync(service, panels);
        Assert.Equal((312, true, 200, false), (panels.Tables.Width, panels.Tables.IsOpen, panels.Sql.Width, panels.Sql.IsOpen));
    }

    private static async Task LoadAsync(UserPreferencesService service, PanelsViewModel panels)
    {
        var preferences = panels.GetPreferences();
        await service.LoadPanelsAsync(preferences);
        panels.Take(preferences);
    }
}
