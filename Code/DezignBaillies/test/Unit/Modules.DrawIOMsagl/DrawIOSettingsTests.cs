using DrawIOMsagl;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DrawIOSettingsTests
{
    [Theory]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("""{"Unknown":1}""")]
    public void MissingValuesKeepTheirDefaults(string json)
    {
        var settings = DrawIOSettings.Parse(json);
        Assert.Equal(80, settings.TableSpacing);
        Assert.Equal(LinkStyleEnum.Orthogonal, settings.LinkStyle);
        Assert.True(settings.RoundedCorners);
        Assert.Equal(LineJumpsEnum.Arc, settings.LineJumps);
    }

    [Fact]
    public void AllValuesAreRead()
    {
        var settings = DrawIOSettings.Parse(
            """{"TableSpacing":120,"LinkStyle":"Curved","RoundedCorners":false,"LineJumps":"None"}""");
        Assert.Equal(120, settings.TableSpacing);
        Assert.Equal(LinkStyleEnum.Curved, settings.LinkStyle);
        Assert.False(settings.RoundedCorners);
        Assert.Equal(LineJumpsEnum.None, settings.LineJumps);
    }

    [Theory]
    [InlineData("""{"LinkStyle":"Zigzag"}""", "LinkStyle")]
    [InlineData("""{"LineJumps":2}""", "LineJumps")]
    [InlineData("""{"TableSpacing":"wide"}""", "TableSpacing")]
    [InlineData("""{"TableSpacing":-5}""", "TableSpacing must be between 20 and 1000")]
    [InlineData("{", "Invalid draw.io settings")]
    public void InvalidValueIsExplained(string json, string expected)
    {
        Assert.Contains(expected, Assert.Throws<InvalidDataException>(() => DrawIOSettings.Parse(json)).Message);
    }
}
