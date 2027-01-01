using System.Text.Json;
using System.Windows.Media;
using MermaidWPF;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class ViewerTests
{
    [Theory]
    [InlineData("#2d2d30", "#f3f4f6", "dark")]
    [InlineData("#f5f7fb", "#1f2937", "light")]
    public void ThemeUsesTheApplicationColors(string background, string text, string scheme)
    {
        var message = PageTheme.CreateMessage(Parse(background), Parse(text), Parse("#010203"), Parse("#101112"),
            Parse("#202122"), Parse("#303132"), Parse("#404142"));
        using var theme = JsonDocument.Parse(message);
        var colors = theme.RootElement;

        Assert.Equal(scheme, colors.GetProperty("scheme").GetString());
        Assert.Equal(background, colors.GetProperty("background").GetString());
        Assert.Equal(text, colors.GetProperty("text").GetString());
        Assert.Equal("#010203", colors.GetProperty("border").GetString());
        Assert.Equal("#101112", colors.GetProperty("accent").GetString());
        Assert.Equal("#202122", colors.GetProperty("surface").GetString());
        Assert.Equal("#303132", colors.GetProperty("controlBorder").GetString());
        Assert.Equal("#404142", colors.GetProperty("hover").GetString());
    }

    [Fact]
    public void LocalPageUsesTheOfflineOrigin() =>
        Assert.True(OfflineBrowser.IsLocal(OfflineBrowser.Address + "index.html"));

    [Theory]
    [InlineData("https://example.org/index.html")]
    [InlineData("https://mermaid-viewer.invalid.example.org/index.html")]
    [InlineData("https://mermaid-viewer.invalid@example.org/index.html")]
    [InlineData("http://mermaid-viewer.invalid/index.html")]
    [InlineData("file:///C:/index.html")]
    [InlineData("data:text/html,Hello")]
    public void OtherOriginsAreRefused(string address) =>
        Assert.False(OfflineBrowser.IsLocal(address));

    private static Color Parse(string code) => (Color)ColorConverter.ConvertFromString(code);
}
