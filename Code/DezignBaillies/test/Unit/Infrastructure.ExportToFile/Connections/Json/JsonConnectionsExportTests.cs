using DezignBaillies.Application;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Export;
using ExportToFile;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public sealed class JsonConnectionsExportTests
{
    private EntityFactory Factory { get; set; } = new();
    private IExportService Service { get; set; } = new ExportService(TimeProvider.System);

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "{}")]
    [InlineData("  ", "{}")]
    [InlineData("module", null)]
    [InlineData("module", "")]
    [InlineData("module", "  ")]
    [InlineData("module", "null")]
    [InlineData("module", "{\"Password\":\"TestSecret\"")]
    public async Task InvalidConnectionIsIdentifiedWithoutDisclosingSettings(string? contributionId, string? json)
    {
        var settings = contributionId is null ? null : Factory.CreateConnectionSettings(contributionId, json);
        IList<IDatabase> databases = [Factory.CreateDatabase(1, "Sales", null, settings, null)];

        // An empty path ensures validation must succeed before the writer can be used.
        var error = await Assert.ThrowsAsync<InvalidDataException>(() =>
            Service.ExportAsync(databases, ExportFormatEnum.Json, string.Empty));

        Assert.Contains("Sales", error.Message);
        Assert.DoesNotContain("TestSecret", error.ToString());
    }

    [Theory]
    [InlineData(ExportFormatEnum.Html)]
    [InlineData(ExportFormatEnum.Markdown)]
    public async Task DocumentationFormatsRejectConnections(ExportFormatEnum format)
    {
        var settings = Factory.CreateConnectionSettings("module", "{}");
        IList<IDatabase> databases = [Factory.CreateDatabase(1, "Sales", null, settings, null)];

        Assert.False(await Service.ExportAsync(databases, format, string.Empty));
    }

    [Fact]
    public async Task JsonDoesNotExportAnArbitraryObject()
    {
        Assert.False(await Service.ExportAsync(new object(), ExportFormatEnum.Json, string.Empty));
    }
}
