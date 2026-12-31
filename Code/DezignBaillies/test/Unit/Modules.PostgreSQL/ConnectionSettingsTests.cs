using System.IO;
using PostgreSQL;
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
            Server = "server", Database = " Sales ", Authentication = AuthenticationEnum.PasswordFile, UserName = "user",
            Password = "secret", Encryption = EncryptionEnum.VerifyCa, ConnectTimeout = 9
        }.ToJson();

        Assert.Contains("\"PasswordFile\"", json);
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
