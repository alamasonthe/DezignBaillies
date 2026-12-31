using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using Npgsql;

namespace PostgreSQL;

public static class ServerConnection
{
    // Older servers do not record the objects used by a function.
    private static int MinimumVersion { get; set; } = 14;

    /// <summary>Returns the databases of the server that the user can open.</summary>
    public static async Task<IList<string>> GetDatabaseNamesAsync(string connectionSettingsJson)
    {
        await using var connection = await OpenAnyDatabaseAsync(connectionSettingsJson.ToConnectionSettings());
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT datname::text FROM pg_catalog.pg_database
            WHERE datallowconn AND NOT datistemplate AND pg_catalog.has_database_privilege(oid, 'CONNECT')
            ORDER BY datname
            """;
        await using var reader = await command.ExecuteReaderAsync();
        var names = new List<string>();
        while (await reader.ReadAsync())
            names.Add(reader.GetString(0));

        return names;
    }

    // PostgreSQL always connects to one database. "postgres" is made for this, but it can be missing or refused.
    private static async Task<NpgsqlConnection> OpenAnyDatabaseAsync(ConnectionSettings settings)
    {
        try
        {
            return await OpenAsync(settings, "postgres");
        }
        catch (InvalidOperationException error) when (!string.IsNullOrWhiteSpace(settings.Database) && error.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.InvalidCatalogName or PostgresErrorCodes.InsufficientPrivilege or PostgresErrorCodes.InvalidAuthorizationSpecification
        })
        {
            return await OpenAsync(settings, settings.Database);
        }
    }

    /// <exception cref="InvalidDataException">The settings are incomplete or not valid.</exception>
    /// <exception cref="InvalidOperationException">The connection failed. The message is for the user.</exception>
    internal static async Task<NpgsqlConnection> OpenAsync(ConnectionSettings settings, string database, CancellationToken cancellationToken = default)
    {
        var connection = new NpgsqlConnection(ConnectionStringFactory.Create(settings, database));
        try
        {
            await connection.OpenAsync(cancellationToken);
            if (connection.PostgreSqlVersion.Major < MinimumVersion)
                throw new InvalidOperationException(
                    $"This server uses PostgreSQL {connection.PostgreSqlVersion}. PostgreSQL {MinimumVersion} or later is required.");

            return connection;
        }
        catch (Exception error) when (error is InvalidOperationException or OperationCanceledException)
        {
            await connection.DisposeAsync();
            throw;
        }
        catch (Exception error) when (error is NpgsqlException or SocketException or TimeoutException or AuthenticationException
            or CryptographicException or IOException or UnauthorizedAccessException)
        {
            await connection.DisposeAsync();
            throw new InvalidOperationException(GetMessage(error, settings, database), error);
        }
    }

    // The server and Windows write some messages in their own language.
    private static string GetMessage(Exception error, ConnectionSettings settings, string database)
    {
        if (error is PostgresException refused)
            return refused.SqlState switch
            {
                PostgresErrorCodes.InvalidPassword or PostgresErrorCodes.InvalidAuthorizationSpecification =>
                    $"The server refused the login. Check the authentication, the user name, the password and the encryption. The server answered: {refused.MessageText}",
                PostgresErrorCodes.InvalidCatalogName => $"The database '{database}' does not exist on this server.",
                PostgresErrorCodes.InsufficientPrivilege => $"This user cannot open the database '{database}'.",
                _ => refused.MessageText
            };

        if (error is TimeoutException || error.InnerException is TimeoutException)
            return $"The server '{settings.Server}' did not answer in time on port {settings.Port}.";
        if (error is SocketException || error.InnerException is SocketException)
            return $"The server '{settings.Server}' cannot be reached on port {settings.Port}. Check the server, the port and the firewall.";
        if (error is AuthenticationException || error.InnerException is AuthenticationException)
            return "This computer does not trust the certificate of the server, or it belongs to another server name. Select the root certificate of the server, or another encryption, in the advanced options.";
        if ((error.InnerException ?? error) is CryptographicException or IOException { InnerException: null } or UnauthorizedAccessException)
            return $"A certificate file cannot be read. {(error.InnerException ?? error).Message}";
        if (error.Message.Contains("SSL"))
            return $"{error.Message} If the server does not support encryption, select another one in the advanced options.";

        return error.Message;
    }
}
