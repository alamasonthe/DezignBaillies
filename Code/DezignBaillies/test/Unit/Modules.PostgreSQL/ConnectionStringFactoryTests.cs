using System.IO;
using Npgsql;
using PostgreSQL;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class ConnectionStringFactoryTests
{
    [Theory]
    [InlineData(AuthenticationEnum.Password, true, false)]
    [InlineData(AuthenticationEnum.PasswordFile, false, true)]
    [InlineData(AuthenticationEnum.Windows, false, false)]
    [InlineData(AuthenticationEnum.NoPassword, false, false)]
    public void EachAuthenticationUsesOnlyItsFields(AuthenticationEnum authentication, bool usesPassword, bool usesFile)
    {
        var builder = Create(new ConnectionSettings { Authentication = authentication, Password = "a;b='c\"", PasswordFilePath = "pgpass.conf" });

        Assert.Equal("user", builder.Username);
        Assert.Equal(usesPassword ? "a;b='c\"" : null, builder.Password);
        Assert.Equal(usesFile ? "pgpass.conf" : null, builder.Passfile);
    }

    [Fact]
    public void DefaultConnectionIsEncryptedAndChecksTheServer()
    {
        var builder = Create(new ConnectionSettings { Password = "secret" });

        Assert.Equal(("server", 5432, "sales"), (builder.Host, builder.Port, builder.Database));
        Assert.Equal(SslMode.VerifyFull, builder.SslMode);
        Assert.Equal(GssEncryptionMode.Disable, builder.GssEncryptionMode);
        Assert.False(builder.PersistSecurityInfo);
        Assert.False(builder.Pooling);
        Assert.Equal("Dezign'Baillies", builder.ApplicationName);
    }

    [Theory]
    [InlineData(EncryptionEnum.Disable, SslMode.Disable)]
    [InlineData(EncryptionEnum.Prefer, SslMode.Prefer)]
    [InlineData(EncryptionEnum.Require, SslMode.Require)]
    [InlineData(EncryptionEnum.VerifyCa, SslMode.VerifyCA)]
    [InlineData(EncryptionEnum.VerifyFull, SslMode.VerifyFull)]
    public void AdvancedOptionsAreUsed(EncryptionEnum encryption, SslMode mode)
    {
        var builder = Create(new ConnectionSettings
        {
            Port = 6000,
            Password = "secret",
            Encryption = encryption,
            RootCertificatePath = " root.crt ",
            ClientCertificatePath = "client.crt",
            ClientKeyPath = "client.key",
            ClientKeyPassword = " key ",
            ConnectTimeout = 40,
            CommandTimeout = 50,
            AdditionalProperties = "Keepalive=30;Application Name=Other;GSS Encryption Mode=Require"
        });

        Assert.Equal(mode, builder.SslMode);
        Assert.Equal("root.crt", builder.RootCertificate);
        Assert.Equal(("client.crt", "client.key", " key "), (builder.SslCertificate, builder.SslKey, builder.SslPassword));
        Assert.Equal((6000, 40, 50, 30), (builder.Port, builder.Timeout, builder.CommandTimeout, builder.KeepAlive));
        Assert.Equal("Other", builder.ApplicationName);
        Assert.Equal(GssEncryptionMode.Require, builder.GssEncryptionMode);
    }

    [Theory]
    [InlineData("Pwd=hidden", "'Password'")]
    [InlineData("UID=hidden", "'Username'")]
    [InlineData("Server=hidden", "'Host'")]
    [InlineData("Port=5", "'Port'")]
    [InlineData("DB=hidden", "'Database'")]
    [InlineData("Passfile=hidden", "'Passfile'")]
    [InlineData("SslMode=Disable", "'SSL Mode'")]
    [InlineData("SSL Password=hidden", "'SSL Password'")]
    [InlineData("Root Certificate=hidden", "'Root Certificate'")]
    [InlineData("Command Timeout=3", "'Command Timeout'")]
    [InlineData("Unknown=hidden", "nknown")]
    [InlineData("hidden", "initialization string")]
    public void RefusedAdditionalPropertyIsNamedWithoutItsValue(string properties, string expected)
    {
        var error = GetError(new ConnectionSettings { UserName = "user", Password = "secret", AdditionalProperties = properties });

        Assert.Contains(expected, error);
        Assert.DoesNotContain("hidden", error);
    }

    [Fact]
    public void MissingValuesAreRequested()
    {
        Assert.Equal("Enter the server.", GetError(new ConnectionSettings(), ""));
        Assert.Equal("The port must be between 1 and 65535.", GetError(new ConnectionSettings { Port = 70000 }));
        Assert.Equal("Enter the user name.", GetError(new ConnectionSettings()));
        Assert.Equal("Enter the password.", GetError(new ConnectionSettings { UserName = "user" }));
        Assert.Contains("at least 1 second", GetError(new ConnectionSettings { UserName = "user", Password = "secret", CommandTimeout = 0 }));

        // Windows gives its own user name.
        var windows = new ConnectionSettings { Server = "server", Authentication = AuthenticationEnum.Windows };
        Assert.DoesNotContain("Username", ConnectionStringFactory.Create(windows, "sales"));
    }

    private static NpgsqlConnectionStringBuilder Create(ConnectionSettings settings)
    {
        settings.Server = " server ";
        settings.UserName = " user ";
        return new NpgsqlConnectionStringBuilder(ConnectionStringFactory.Create(settings, " sales "));
    }

    private static string GetError(ConnectionSettings settings, string server = "server")
    {
        settings.Server = server;
        return Assert.Throws<InvalidOperationException>(() => ConnectionStringFactory.Create(settings, "sales")).Message;
    }
}
