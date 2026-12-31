using Microsoft.Data.SqlClient;

namespace SqlServer;

public static class ConnectionStringFactory
{
    /// <param name="database">Database to open, or an empty text for the default database of the login.</param>
    /// <exception cref="InvalidOperationException">The settings are incomplete or not valid. The message is for the user.</exception>
    public static string Create(ConnectionSettings settings, string database)
    {
        Check(settings);
        try
        {
            var builder = new SqlConnectionStringBuilder
            {
                ApplicationName = "Dezign'Baillies",
                CurrentLanguage = "us_english",
                // A pool would keep the connection open and repeat the last login error.
                Pooling = false
            };
            AddAdditionalProperties(builder, settings.AdditionalProperties);
            builder.DataSource = settings.Server.Trim();
            builder.InitialCatalog = database.Trim();
            AddAuthentication(builder, settings);
            AddEncryption(builder, settings);
            builder.ConnectTimeout = GetConnectTimeout(settings);
            builder.CommandTimeout = settings.CommandTimeout;
            builder.ApplicationIntent = settings.ReadOnlyIntent ? ApplicationIntent.ReadOnly : ApplicationIntent.ReadWrite;
            if (!string.IsNullOrWhiteSpace(settings.FailoverPartner))
                builder.FailoverPartner = settings.FailoverPartner.Trim();

            return builder.ConnectionString;
        }
        catch (ArgumentException error)
        {
            throw new InvalidOperationException(error.Message, error);
        }
    }

    private static void Check(ConnectionSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.Server))
            throw new InvalidOperationException("Enter the server.");

        var isServicePrincipal = settings.Authentication == AuthenticationEnum.EntraServicePrincipal;
        if (settings.Authentication.RequiresUserName() && string.IsNullOrWhiteSpace(settings.UserName))
            throw new InvalidOperationException(isServicePrincipal ? "Enter the client ID." : "Enter the user name.");

        if (settings.Authentication.UsesPassword() && settings.Password.Length == 0)
            throw new InvalidOperationException(isServicePrincipal ? "Enter the client secret." : "Enter the password.");

        if (settings.ConnectTimeout < 1 || settings.CommandTimeout < 1)
            throw new InvalidOperationException("The timeouts must be at least 1 second.");
    }

    private static void AddAdditionalProperties(SqlConnectionStringBuilder builder, string properties)
    {
        var additional = new SqlConnectionStringBuilder(properties);
        foreach (var name in additional.Keys.Cast<string>().Where(additional.ShouldSerialize))
        {
            if (PageProperties.Contains(name))
                throw new InvalidOperationException($"Remove '{name}' from the additional properties. It has its own field.");

            builder[name] = additional[name];
        }
    }

    // SqlConnectionStringBuilder converts the synonyms, for example "Pwd", to these names.
    private static HashSet<string> PageProperties { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        "Data Source", "Initial Catalog", "Authentication", "Integrated Security", "User ID", "Password",
        "Encrypt", "Trust Server Certificate", "Host Name In Certificate", "Server Certificate",
        "Connect Timeout", "Command Timeout", "Application Intent", "Failover Partner"
    };

    private static void AddAuthentication(SqlConnectionStringBuilder builder, ConnectionSettings settings)
    {
        if (settings.Authentication == AuthenticationEnum.Windows)
        {
            builder.IntegratedSecurity = true;
            return;
        }

        builder.Authentication = settings.Authentication switch
        {
            AuthenticationEnum.SqlLogin => SqlAuthenticationMethod.SqlPassword,
            AuthenticationEnum.EntraInteractive => SqlAuthenticationMethod.ActiveDirectoryInteractive,
            AuthenticationEnum.EntraIntegrated => SqlAuthenticationMethod.ActiveDirectoryIntegrated,
            AuthenticationEnum.EntraServicePrincipal => SqlAuthenticationMethod.ActiveDirectoryServicePrincipal,
            AuthenticationEnum.EntraManagedIdentity => SqlAuthenticationMethod.ActiveDirectoryManagedIdentity,
            AuthenticationEnum.EntraWorkloadIdentity => SqlAuthenticationMethod.ActiveDirectoryWorkloadIdentity,
            AuthenticationEnum.EntraDefault => SqlAuthenticationMethod.ActiveDirectoryDefault,
            _ => throw new InvalidOperationException("Select an authentication.")
        };
        if (!string.IsNullOrWhiteSpace(settings.UserName))
            builder.UserID = settings.UserName.Trim();
        if (settings.Authentication.UsesPassword())
            builder.Password = settings.Password;
    }

    private static void AddEncryption(SqlConnectionStringBuilder builder, ConnectionSettings settings)
    {
        builder.Encrypt = settings.Encryption switch
        {
            EncryptionEnum.Optional => SqlConnectionEncryptOption.Optional,
            EncryptionEnum.Strict => SqlConnectionEncryptOption.Strict,
            _ => SqlConnectionEncryptOption.Mandatory
        };
        builder.TrustServerCertificate = settings.TrustServerCertificate;
        if (!string.IsNullOrWhiteSpace(settings.HostNameInCertificate))
            builder.HostNameInCertificate = settings.HostNameInCertificate.Trim();
        if (!string.IsNullOrWhiteSpace(settings.ServerCertificatePath))
            builder.ServerCertificate = settings.ServerCertificatePath.Trim();
    }

    // The timeout includes the time that the user needs to sign in.
    private static int GetConnectTimeout(ConnectionSettings settings)
    {
        return settings.Authentication == AuthenticationEnum.EntraInteractive
            ? Math.Max(settings.ConnectTimeout, 180)
            : settings.ConnectTimeout;
    }
}
