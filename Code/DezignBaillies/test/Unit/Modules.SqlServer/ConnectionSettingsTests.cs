using System.IO;
using SqlServer;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class ConnectionSettingsTests
{
    [Fact]
    public void SettingsAreRestoredFromTheirJson()
    {
        var json = new ConnectionSettings
        {
            Server = "server", Database = " Sales ", Authentication = AuthenticationEnum.SqlLogin, UserName = "user",
            Password = "secret", Encryption = EncryptionEnum.Strict, ConnectTimeout = 9
        }.ToJson();

        Assert.Contains("\"SqlLogin\"", json);
        Assert.Equal(json, json.ToConnectionSettings().ToJson());
        Assert.Equal("Sales", json.ToConnectionSettings().GetBaseName());
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("""{"Password":"secret","Authentication":"secret"}""")]
    [InlineData("""{"Password":"secret" secret""")]
    public void InvalidJsonIsReportedWithoutItsContent(string json)
    {
        var error = Assert.Throws<InvalidOperationException>(() => json.ToConnectionSettings());

        Assert.DoesNotContain("secret", error.ToString());
    }
}
