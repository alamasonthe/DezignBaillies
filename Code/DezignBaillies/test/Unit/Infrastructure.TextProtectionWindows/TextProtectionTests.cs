using TextProtectionWindows;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class TextProtectionTests
{
    private TextProtection Protection { get; set; } = new();

    [Theory]
    [InlineData("")]
    [InlineData("{\"Password\":\"Été 'secret';=\"}")]
    public void ProtectedTextIsUnreadableThenRestored(string text)
    {
        var protectedText = Protection.Protect(text);

        Assert.DoesNotContain("secret", protectedText);
        Assert.Equal(text, Protection.Unprotect(protectedText));
    }

    [Theory]
    [InlineData("not base 64")]
    [InlineData("AAAA")]
    public void TextProtectedElsewhereGivesNull(string protectedText)
    {
        Assert.Null(Protection.Unprotect(protectedText));
    }
}
