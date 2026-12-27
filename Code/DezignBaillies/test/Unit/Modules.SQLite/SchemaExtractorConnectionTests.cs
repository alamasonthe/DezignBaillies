using System.Text.Json;
using SQLite;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class SchemaExtractorConnectionTests
{
    [Fact]
    public void EmptySettingsContainAnEmptyDatabaseFilePath()
    {
        var json = new SchemaExtractor(null!).CreateEmptyConnectionSettings();
        using var document = JsonDocument.Parse(json);
        Assert.Equal(string.Empty, document.RootElement.GetProperty("DatabaseFilePath").GetString());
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
        var result = await new SchemaExtractor(null!).TryConnectionAsync(json);
        Assert.False(result.Success);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task EmptyDatabaseInMemoryIsAccepted()
    {
        var settings = new ConnectionSettings { DatabaseFilePath = ":memory:" };
        var result = await new SchemaExtractor(null!).TryConnectionAsync(settings.ToJson());
        Assert.True(result.Success);
        Assert.Null(result.ErrorMessage);
    }
}
