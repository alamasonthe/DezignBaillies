using System.Text.Json;
using SQLite;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DatabaseAnalysisConnectionTests
{
    [Fact]
    public void EmptySettingsContainAnEmptyDatabaseFilePath()
    {
        var json = new DatabaseAnalysis(null!, null!).CreateConnectionSettings();
        using var document = JsonDocument.Parse(json);
        Assert.Equal(string.Empty, document.RootElement.GetProperty("DatabaseFilePath").GetString());
    }

    [Fact]
    public void BaseNameIsTheFileNameWithoutItsExtension()
    {
        Assert.Equal("Sales.2026", new ConnectionSettings { DatabaseFilePath = @"C:\Data\Sales.2026.db" }.GetBaseName());
        Assert.Empty(new ConnectionSettings().GetBaseName());
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("null")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"DatabaseFilePath":null}""")]
    [InlineData("""{"DatabaseFilePath":42}""")]
    [InlineData("""{"DatabaseFilePath":""}""")]
    [InlineData("""{"DatabaseFilePath":"  "}""")]
    public async Task InvalidSettingsReturnAnExplanation(string json)
    {
        var result = await new DatabaseAnalysis(null!, null!).TryConnectionAsync(json);
        Assert.False(result.Success);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task EmptyDatabaseInMemoryIsAccepted()
    {
        var settings = new ConnectionSettings { DatabaseFilePath = ":memory:" };
        var result = await new DatabaseAnalysis(null!, null!).TryConnectionAsync(settings.ToJson());
        Assert.True(result.Success);
        Assert.Null(result.ErrorMessage);
    }
}
