using Npgsql;

namespace PostgreSQL;

public static class ConnectionStringFactory
{
    /// <exception cref="InvalidOperationException">The settings are incomplete or not valid. The message is for the user.</exception>
    public static string Create(ConnectionSettings settings, string database)
    {
        Check(settings);
        try
        {
            var builder = new NpgsqlConnectionStringBuilder
            {
                ApplicationName = "Dezign'Baillies",
                // A pool would keep the connection open.
                Pooling = false,
                // Npgsql would prefer this encryption to the one selected in the page.
                GssEncryptionMode = GssEncryptionMode.Disable
            };
            AddAdditionalProperties(builder, settings.AdditionalProperties);
            builder.Host = settings.Server.Trim();
            builder.Port = settings.Port;
            builder.Database = database.Trim();
            AddAuthentication(builder, settings);
            AddEncryption(builder, settings);
            builder.Timeout = settings.ConnectTimeout;
            builder.CommandTimeout = settings.CommandTimeout;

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

        if (settings.Port is < 1 or > 65535)
            throw new InvalidOperationException("The port must be between 1 and 65535.");

        // Windows knows the name of its own user.
        if (settings.Authentication != AuthenticationEnum.Windows && string.IsNullOrWhiteSpace(settings.UserName))
            throw new InvalidOperationException("Enter the user name.");

        if (settings.Authentication == AuthenticationEnum.Password && settings.Password.Length == 0)
            throw new InvalidOperationException("Enter the password.");

        if (settings.ConnectTimeout < 1 || settings.CommandTimeout < 1)
            throw new InvalidOperationException("The timeouts must be at least 1 second.");
    }

    private static void AddAdditionalProperties(NpgsqlConnectionStringBuilder builder, string properties)
    {
        // The builder converts the synonyms, for example "Pwd", to the names of the documentation.
        var additional = new NpgsqlConnectionStringBuilder(properties);
        foreach (var name in additional.Keys)
        {
            if (PageProperties.Contains(name))
                throw new InvalidOperationException($"Remove '{name}' from the additional properties. It has its own field.");

            builder[name] = additional[name];
        }
    }

    private static HashSet<string> PageProperties { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        "Host", "Port", "Database", "Username", "Password", "Passfile", "SSL Mode", "Root Certificate", "SSL Certificate", "SSL Key",
        "SSL Password", "Timeout", "Command Timeout"
    };

    private static void AddAuthentication(NpgsqlConnectionStringBuilder builder, ConnectionSettings settings)
    {
        if (!string.IsNullOrWhiteSpace(settings.UserName))
            builder.Username = settings.UserName.Trim();
        if (settings.Authentication == AuthenticationEnum.Password)
            builder.Password = settings.Password;
        if (settings.Authentication == AuthenticationEnum.PasswordFile && !string.IsNullOrWhiteSpace(settings.PasswordFilePath))
            builder.Passfile = settings.PasswordFilePath.Trim();
    }

    private static void AddEncryption(NpgsqlConnectionStringBuilder builder, ConnectionSettings settings)
    {
        builder.SslMode = settings.Encryption switch
        {
            EncryptionEnum.Disable => SslMode.Disable,
            EncryptionEnum.Prefer => SslMode.Prefer,
            EncryptionEnum.Require => SslMode.Require,
            EncryptionEnum.VerifyCa => SslMode.VerifyCA,
            _ => SslMode.VerifyFull
        };
        if (!string.IsNullOrWhiteSpace(settings.RootCertificatePath))
            builder.RootCertificate = settings.RootCertificatePath.Trim();
        if (!string.IsNullOrWhiteSpace(settings.ClientCertificatePath))
            builder.SslCertificate = settings.ClientCertificatePath.Trim();
        if (!string.IsNullOrWhiteSpace(settings.ClientKeyPath))
            builder.SslKey = settings.ClientKeyPath.Trim();
        if (settings.ClientKeyPassword.Length > 0)
            builder.SslPassword = settings.ClientKeyPassword;
    }
}
