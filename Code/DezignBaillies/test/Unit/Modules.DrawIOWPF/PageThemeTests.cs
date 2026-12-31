using System.Windows.Media;
using DrawIOWPF;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class PageThemeTests
{
    [Theory]
    [InlineData("#2D2D30", "#F3F4F6", "dark")]
    [InlineData("#F5F7FB", "#1F2937", "light")]
    [InlineData("#000000", "#FFFFFF", "dark")]
    [InlineData("#FFFFFF", "#000000", "light")]
    public void SchemeDependsOnTheColors(string background, string text, string scheme)
    {
        var message = PageTheme.CreateMessage(Parse(background), Parse(text), Parse("#0A0B0C"), Parse("#0D0E0F"), Parse("#010203"), Parse("#040506"), Parse("#070809"));

        Assert.Equal($$"""{"scheme":"{{scheme}}","background":"{{background.ToLowerInvariant()}}","text":"{{text.ToLowerInvariant()}}","border":"#0a0b0c","accent":"#0d0e0f","surface":"#010203","controlBorder":"#040506","hover":"#070809"}""", message);
    }

    private static Color Parse(string code) => (Color)ColorConverter.ConvertFromString(code);
}
