using DezignBaillies.Application;
using DezignBaillies.ViewModels.Databases;
using TestSupport;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DisplaySettingsViewModelTests
{
    private DisplayModelStorageStub Storage { get; set; } = new();

    [Fact]
    public async Task ChoiceIsAppliedOnlyWhenItIsSaved()
    {
        var sales = Storage.Add(1, "Sales");
        Storage.Add(2, "Archives");
        var settings = new DisplaySettingsViewModel(Storage.CreateService());
        await settings.LoadAsync("test", sales);
        Assert.Equal(["Its own", "Same as Archives"], settings.Items.Select(item => item.Name));
        Assert.Equal((true, false, "Its own"), (settings.HasChoice, settings.IsChanged, settings.Selected!.Name));

        settings.Selected = settings.Items[1];
        Assert.True(settings.IsChanged);
        Assert.Equal(1, Storage.Find(sales).Id);
        Assert.Null(await settings.SaveAsync(sales));
        Assert.Equal(2, Storage.Find(sales).Id);

        Storage.Error = "The database is locked.";
        Assert.Equal("The database is locked.", await settings.SaveAsync(sales));
    }

    [Fact]
    public async Task NewDatabaseAndRemovedSourceAreNamed()
    {
        var sales = Storage.Add(1, "Sales");
        var archives = Storage.Add(2, "Archives");
        await Storage.UseAsync(sales, Storage.Models[1]);
        Storage.Models[1].Owner = null;
        Storage.Models[1].Databases = [sales];
        Storage.Models.Add(new EntityFactory().CreateDisplayModel(3, "Stock", archives, [sales]));

        var settings = new DisplaySettingsViewModel(Storage.CreateService());
        await settings.LoadAsync("test", null);
        Assert.Equal(["Its own", "Same as Archives (removed)", "Own settings of Stock"], settings.Items.Select(item => item.Name));
        Assert.False(settings.IsChanged);

        // The other type of database has nothing in common.
        await settings.LoadAsync("other", null);
        Assert.False(settings.HasChoice);
    }
}
