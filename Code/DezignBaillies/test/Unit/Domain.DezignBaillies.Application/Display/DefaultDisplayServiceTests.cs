using DezignBaillies.Application;
using DezignBaillies.Application.Display;
using DezignBaillies.Contracts.Diagrams;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DefaultDisplayServiceTests
{
    private EntityFactory Factory { get; set; } = new();
    private TestSettingsRepository Settings { get; set; } = new();

    [Theory]
    [InlineData(null, 50, false)]
    [InlineData(null, 51, true)]
    [InlineData("many", 50, false)]
    [InlineData("-1", 51, true)]
    [InlineData("3", 3, false)]
    [InlineData("3", 4, true)]
    [InlineData("0", 1, true)]
    public async Task DatabaseIsLargeAboveTheLimitOfTheSettings(string? setting, int tableCount, bool expected)
    {
        if (setting is not null)
            Settings.Values["FullDiagramTableLimit"] = setting;

        // The tables of every schema are counted.
        var tables = Enumerable.Range(1, tableCount).Select(index => Factory.CreateTable("dbo", $"Table{index}", [], null, [])).ToList();
        var structure = Factory.CreateDatabaseStructure([Factory.CreateSchema(null, "dbo", tables.Take(1).ToList(), [], [], []),
            Factory.CreateSchema(null, "sales", tables.Skip(1).ToList(), [], [], [])]);
        Assert.Equal(expected, await CreateService().IsLargeAsync(structure));
    }

    [Theory]
    [InlineData(null, ColumnDisplayEnum.All)]
    [InlineData("Keys", ColumnDisplayEnum.Keys)]
    [InlineData("None", ColumnDisplayEnum.None)]
    [InlineData("7", ColumnDisplayEnum.All)]
    public async Task DefaultColumnsComeFromTheSettings(string? value, ColumnDisplayEnum expected)
    {
        if (value is not null)
            Settings.Values["ColumnDisplay"] = value;
        Assert.Equal(expected, await CreateService().GetDefaultColumnDisplayAsync());
    }

    private DefaultDisplayService CreateService() => new(Settings);
}
