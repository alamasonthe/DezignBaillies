using System.IO;
using Microsoft.Data.SqlClient;
using SqlServer;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class ConnectionStringFactoryTests
{
    [Theory]
    [InlineData(AuthenticationEnum.SqlLogin, SqlAuthenticationMethod.SqlPassword, true)]
    [InlineData(AuthenticationEnum.EntraInteractive, SqlAuthenticationMethod.ActiveDirectoryInteractive, false)]
    [InlineData(AuthenticationEnum.EntraIntegrated, SqlAuthenticationMethod.ActiveDirectoryIntegrated, false)]
    [InlineData(AuthenticationEnum.EntraServicePrincipal, SqlAuthenticationMethod.ActiveDirectoryServicePrincipal, true)]
    [InlineData(AuthenticationEnum.EntraManagedIdentity, SqlAuthenticationMethod.ActiveDirectoryManagedIdentity, false)]
    [InlineData(AuthenticationEnum.EntraWorkloadIdentity, SqlAuthenticationMethod.ActiveDirectoryWorkloadIdentity, false)]
    [InlineData(AuthenticationEnum.EntraDefault, SqlAuthenticationMethod.ActiveDirectoryDefault, false)]
    public void EachAuthenticationUsesOnlyItsFields(AuthenticationEnum authentication, SqlAuthenticationMethod method, bool usesPassword)
    {
        var builder = Create(new ConnectionSettings { Authentication = authentication, UserName = "user", Password = "a;b='c\"" });

        Assert.Equal(method, builder.Authentication);
        Assert.False(builder.IntegratedSecurity);
        Assert.Equal("user", builder.UserID);
        Assert.Equal(usesPassword ? "a;b='c\"" : "", builder.Password);

        // The driver also refuses the combinations that it does not support.
        using var connection = new SqlConnection(builder.ConnectionString);
        Assert.Equal("Sales", connection.Database);
    }

    [Fact]
    public void WindowsAuthenticationIgnoresTheOtherIdentities()
    {
        var builder = Create(new ConnectionSettings { UserName = "user", Password = "secret" });

        Assert.True(builder.IntegratedSecurity);
        Assert.Empty(builder.UserID);
        Assert.Empty(builder.Password);
    }

    [Theory]
    [InlineData("server")]
    [InlineData(@"server\instance")]
    [InlineData("server.company.com,1435")]
    [InlineData("tcp:[2001:db8::1],1433")]
    [InlineData(@"np:\\server\pipe\sql\query")]
    [InlineData(@"(localdb)\MyInstance")]
    [InlineData("tcp:company.database.windows.net,1433")]
    public void ServerIsKeptAsWritten(string server)
    {
        var settings = new ConnectionSettings { Server = $" {server} " };

        Assert.Equal(server, new SqlConnectionStringBuilder(ConnectionStringFactory.Create(settings, "")).DataSource);
    }

    [Fact]
    public void DefaultConnectionIsEncryptedAndChecksTheCertificate()
    {
        var builder = Create(new ConnectionSettings());

        Assert.Equal(SqlConnectionEncryptOption.Mandatory, builder.Encrypt);
        Assert.False(builder.TrustServerCertificate);
        Assert.False(builder.PersistSecurityInfo);
        Assert.Equal("Dezign'Baillies", builder.ApplicationName);
    }

    [Fact]
    public void AdvancedOptionsAreUsed()
    {
        var builder = Create(new ConnectionSettings
        {
            Encryption = EncryptionEnum.Strict,
            TrustServerCertificate = true,
            HostNameInCertificate = "sql.company.com",
            ServerCertificatePath = @"C:\Certificates\sql.cer",
            ConnectTimeout = 40,
            CommandTimeout = 50,
            ReadOnlyIntent = true,
            FailoverPartner = "other",
            AdditionalProperties = "Packet Size=4096;MultiSubnetFailover=false;App=Other"
        });

        Assert.Equal(SqlConnectionEncryptOption.Strict, builder.Encrypt);
        Assert.True(builder.TrustServerCertificate);
        Assert.Equal("sql.company.com", builder.HostNameInCertificate);
        Assert.Equal(@"C:\Certificates\sql.cer", builder.ServerCertificate);
        Assert.Equal(40, builder.ConnectTimeout);
        Assert.Equal(50, builder.CommandTimeout);
        Assert.Equal(ApplicationIntent.ReadOnly, builder.ApplicationIntent);
        Assert.Equal("other", builder.FailoverPartner);
        Assert.Equal(4096, builder.PacketSize);
        Assert.False(builder.MultiSubnetFailover);
        Assert.Equal("Other", builder.ApplicationName);
    }

    [Fact]
    public void InteractiveSignInLeavesTimeToTheUser()
    {
        Assert.Equal(180, Create(new ConnectionSettings { Authentication = AuthenticationEnum.EntraInteractive }).ConnectTimeout);
    }

    [Theory]
    [InlineData("Pwd=hidden", "'Password'")]
    [InlineData("UID=hidden", "'User ID'")]
    [InlineData("Addr=hidden", "'Data Source'")]
    [InlineData("Trusted_Connection=true", "'Integrated Security'")]
    [InlineData("Authentication=Active Directory Default", "'Authentication'")]
    [InlineData("TrustServerCertificate=true", "'Trust Server Certificate'")]
    [InlineData("Encrypt=false", "'Encrypt'")]
    [InlineData("Timeout=3", "'Connect Timeout'")]
    [InlineData("Unknown=hidden", "'unknown'")]
    [InlineData("hidden", "initialization string")]
    [InlineData("Packet Size=1", "'Packet Size'")]
    public void RefusedAdditionalPropertyIsNamedWithoutItsValue(string properties, string expected)
    {
        var error = GetError(new ConnectionSettings { AdditionalProperties = properties });

        Assert.Contains(expected, error);
        Assert.DoesNotContain("hidden", error);
    }

    [Fact]
    public void MissingValuesAreRequested()
    {
        Assert.Equal("Enter the server.", GetError(new ConnectionSettings(), ""));
        Assert.Equal("Enter the user name.", GetError(new ConnectionSettings { Authentication = AuthenticationEnum.SqlLogin }));
        Assert.Equal("Enter the password.", GetError(new ConnectionSettings { Authentication = AuthenticationEnum.SqlLogin, UserName = "user" }));
        Assert.Equal("Enter the client ID.", GetError(new ConnectionSettings { Authentication = AuthenticationEnum.EntraServicePrincipal }));
        Assert.Equal("Enter the client secret.", GetError(new ConnectionSettings { Authentication = AuthenticationEnum.EntraServicePrincipal, UserName = "id" }));
        Assert.Contains("at least 1 second", GetError(new ConnectionSettings { CommandTimeout = 0 }));
    }

    private static SqlConnectionStringBuilder Create(ConnectionSettings settings)
    {
        settings.Server = "server";
        return new SqlConnectionStringBuilder(ConnectionStringFactory.Create(settings, "Sales"));
    }

    private static string GetError(ConnectionSettings settings, string server = "server")
    {
        settings.Server = server;
        return Assert.Throws<InvalidOperationException>(() => ConnectionStringFactory.Create(settings, "Sales")).Message;
    }
}
