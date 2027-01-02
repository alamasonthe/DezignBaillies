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
        var repository = new SettingsRepositoryStub();
        var service = new UserPreferencesService(repository, new PathServiceStub());
        var path = await service.LoadDatabasePathAsync();
        var theme = await service.LoadThemeAsync();
        Assert.Equal("Light", theme.Value);
        Assert.Null(await service.SaveChangesAsync([path, theme]));
        Assert.Empty(repository.Writes);

        path.Value = "new.db";
        theme.Value = "Dark";
        Assert.Same(theme, await service.SaveChangesAsync([path, theme]));
        Assert.Equal("new.db", path.InitialValue);
        Assert.Equal("Light", theme.InitialValue);
        Assert.Same(theme, await service.SaveChangesAsync([path, theme]));
        Assert.Equal(["DatabasePath", "Theme", "Theme"], repository.Writes);
    }

    [Fact]
    public async Task PanelsAreSavedAndAnInvalidValueKeepsTheDefault()
    {
        var repository = new SettingsRepositoryStub();
        var service = new UserPreferencesService(repository, new PathServiceStub());
        var panels = new PanelsViewModel();
        await LoadAsync(service, panels);
        Assert.Equal((264, true, 300, true), (panels.Tables.Width, panels.Tables.IsOpen, panels.Sql.Width, panels.Sql.IsOpen));

        panels.Tables.Width = 312.6;
        panels.Sql.IsOpen = false;
        await service.SavePanelsAsync(panels.GetPreferences());
        Assert.Equal(["TablesPanelWidth=312", "TablesPanelOpen=true", "SqlPanelWidth=300", "SqlPanelOpen=false"],
            repository.Values.Select(item => $"{item.Key}={item.Value}"));

        repository.Values["SqlPanelWidth"] = "3";
        panels = new PanelsViewModel();
        await LoadAsync(service, panels);
        Assert.Equal((312, true, 200, false), (panels.Tables.Width, panels.Tables.IsOpen, panels.Sql.Width, panels.Sql.IsOpen));
    }

    [Fact]
    public void DatabasePathIsAFullFilePathInAnExistingFolder()
    {
        // An empty folder is accepted, and so is a file that exists.
        var paths = new PathServiceStub { Folders = { [@"C:\Data"] = true, [@"C:\Data\Empty"] = false }, Files = [@"C:\Data\old.db"] };
        var service = new UserPreferencesService(new SettingsRepositoryStub(), paths);
        foreach (var path in new[] { @"C:\Data\new.db", @"C:\Data\old.db", @"C:\Data\Empty\new.db" })
            Assert.True(service.IsValidDatabasePath(path), path);
        foreach (var path in new[] { "", "new.db", @"C:\Data\Empty", @"C:\Data\", @"C:\Missing\new.db", @"C:\Data\a?.db" })
            Assert.False(service.IsValidDatabasePath(path), path);

        Assert.Equal(@"C:\Data", service.FindDatabaseFolder(@" C:\Data\new.db "));
        Assert.Null(service.FindDatabaseFolder(@"C:\Missing\new.db"));
        Assert.Null(service.FindDatabaseFolder(""));
    }

    private static async Task LoadAsync(UserPreferencesService service, PanelsViewModel panels)
    {
        var preferences = panels.GetPreferences();
        await service.LoadPanelsAsync(preferences);
        panels.Take(preferences);
    }
}
