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
        var json = new DatabaseAnalysis(null!).CreateConnectionSettings();
        using var document = JsonDocument.Parse(json);
        Assert.Equal(string.Empty, document.RootElement.GetProperty("DatabaseFilePath").GetString());
    }

    [Fact]
    public void ProposedNameIsTheFileNameWithoutItsExtension()
    {
        var json = new ConnectionSettings { DatabaseFilePath = @"C:\Data\Sales.2026.db" }.ToJson();
        Assert.Equal("Sales.2026", new DatabaseAnalysis(null!).ProposeName(json));
        Assert.Equal("Sales.2026", new SQLiteWPF.DatabaseAnalysis(null!).ProposeName(json));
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
        var result = await new DatabaseAnalysis(null!).TryConnectionAsync(json);
        Assert.False(result.Success);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task EmptyDatabaseInMemoryIsAccepted()
    {
        var settings = new ConnectionSettings { DatabaseFilePath = ":memory:" };
        var result = await new DatabaseAnalysis(null!).TryConnectionAsync(settings.ToJson());
        Assert.True(result.Success);
        Assert.Null(result.ErrorMessage);
    }
}
