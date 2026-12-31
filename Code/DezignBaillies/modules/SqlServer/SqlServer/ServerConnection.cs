using Microsoft.Data.SqlClient;

namespace SqlServer;

public static class ServerConnection
{
    /// <summary>Returns the databases of the server that the login can open.</summary>
    public static async Task<IList<string>> GetDatabaseNamesAsync(string connectionSettingsJson)
    {
        await using var connection = await OpenAsync(connectionSettingsJson.ToConnectionSettings(), "");
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT name FROM sys.databases
            WHERE name NOT IN ('master', 'model', 'msdb', 'tempdb') AND HAS_DBACCESS(name) = 1
            ORDER BY name
            """;
        await using var reader = await command.ExecuteReaderAsync();
        var names = new List<string>();
        while (await reader.ReadAsync())
            names.Add(reader.GetString(0));

        return names;
    }

    /// <exception cref="InvalidDataException">The settings are incomplete or not valid.</exception>
    /// <exception cref="InvalidOperationException">The connection failed. The message is for the user.</exception>
    internal static async Task<SqlConnection> OpenAsync(ConnectionSettings settings, string database, CancellationToken cancellationToken = default)
    {
        var connection = new SqlConnection(ConnectionStringFactory.Create(settings, database));
        try
        {
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
        catch (OperationCanceledException)
        {
            await connection.DisposeAsync();
            throw;
        }
        catch (SqlException error)
        {
            await connection.DisposeAsync();
            cancellationToken.ThrowIfCancellationRequested();
            throw new InvalidOperationException(GetMessage(error, settings), error);
        }
    }

    // The server and Windows write some messages in their own language.
    private static string GetMessage(SqlException error, ConnectionSettings settings)
    {
        var certificateNotTrusted = unchecked((int)0x80090325);
        var otherNameInCertificate = unchecked((int)0x80090322);
        var loginFailed = 18456;
        var databaseNotOpened = 4060;

        if (error.Number == certificateNotTrusted && settings.Encryption == EncryptionEnum.Strict)
            return "This computer does not trust the certificate of the server. Strict encryption always checks it: select the certificate file of the server in the advanced options.";
        if (error.Number == certificateNotTrusted)
            return "This computer does not trust the certificate of the server. If you are sure of this server, select \"Trust the server certificate\" in the advanced options.";
        if (error.Number == otherNameInCertificate)
            return "The certificate belongs to another server name. Check the server, or enter the expected name in \"Host name in certificate\" in the advanced options.";
        if (error.Number == databaseNotOpened)
            return $"The database '{settings.Database}' does not exist on this server, or this login cannot open it.";
        if (error.Number == loginFailed)
            return "The server refused the login. Check the authentication, the user name and the password.";

        return error.Message;
    }
}
