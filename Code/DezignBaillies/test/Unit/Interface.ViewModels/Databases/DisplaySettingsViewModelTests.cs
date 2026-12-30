using DezignBaillies.Application;
using DezignBaillies.ViewModels.Databases;
using TestSupport;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DisplaySettingsViewModelTests
{
    private DisplayModelRepositoryStub Repository { get; set; } = new();

    [Fact]
    public async Task ChoiceIsAppliedOnlyWhenItIsSaved()
    {
        var sales = Repository.Add(1, "Sales");
        Repository.Add(2, "Archives");
        var settings = new DisplaySettingsViewModel(Repository.CreateService());
        await settings.LoadAsync("test", sales);
        Assert.Equal(["Its own", "Same as Archives"], settings.Items.Select(item => item.Name));
        Assert.Equal((true, false, "Its own"), (settings.HasChoice, settings.IsChanged, settings.Selected!.Name));

        settings.Selected = settings.Items[1];
        Assert.True(settings.IsChanged);
        Assert.Equal(1, Repository.Find(sales).Id);
        Assert.Null(await settings.SaveAsync(sales));
        Assert.Equal(2, Repository.Find(sales).Id);

        Repository.Error = "The database is locked.";
        Assert.Equal("The database is locked.", await settings.SaveAsync(sales));
    }

    [Fact]
    public async Task NewDatabaseAndRemovedSourceAreNamed()
    {
        var sales = Repository.Add(1, "Sales");
        var archives = Repository.Add(2, "Archives");
        await Repository.UseAsync(sales, Repository.Models[1]);
        Repository.Models[1].Owner = null;
        Repository.Models[1].Databases = [sales];
        Repository.Models.Add(new EntityFactory().CreateDisplayModel(3, "Stock", archives, [sales]));

        var settings = new DisplaySettingsViewModel(Repository.CreateService());
        await settings.LoadAsync("test", null);
        Assert.Equal(["Its own", "Same as Archives (removed)", "Own settings of Stock"], settings.Items.Select(item => item.Name));
        Assert.False(settings.IsChanged);

        // The other type of database has nothing in common.
        await settings.LoadAsync("other", null);
        Assert.False(settings.HasChoice);
    }
}
