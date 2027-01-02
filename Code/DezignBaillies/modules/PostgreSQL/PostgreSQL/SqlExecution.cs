using System.Data;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Sql;
using Npgsql;

namespace PostgreSQL;

/// <summary>Reads rows from PostgreSQL, in a transaction where the server refuses any change.</summary>
public class SqlExecution(IEntityFactory factory) : ISqlExecution
{
    public async Task<IResultSet> ReadAsync(string connectionSettingsJson, string query, int maximumTextLength, TimeSpan maximumDuration, CancellationToken cancellationToken)
    {
        var settings = connectionSettingsJson.ToConnectionSettings();
        DatabaseAnalysis.CheckDatabase(settings);
        await using var connection = await ServerConnection.OpenAsync(settings, settings.Database, cancellationToken);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(maximumDuration);
        try
        {
            await using var transaction = await connection.BeginTransactionAsync(limit.Token);
            await using var command = connection.CreateCommand();

            // The token already limits the duration.
            command.CommandTimeout = 0;
            command.CommandText = "SET TRANSACTION READ ONLY; SET LOCAL bytea_output = 'hex';";
            await command.ExecuteNonQueryAsync(limit.Token);

            // PostgreSQL writes every value itself, even the ones of the types that this library does not know.
            command.CommandText = query;
            command.AllResultTypesAreUnknown = true;

            // The values are read piece by piece, so a very large one never fills the memory.
            await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SequentialAccess, limit.Token);
            var names = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToList();
            var rows = new List<IList<string?>>();
            while (await reader.ReadAsync(limit.Token))
            {
                var row = new List<string?>();
                for (var index = 0; index < names.Count; index++)
                    row.Add(await reader.IsDBNullAsync(index, limit.Token) ? null : await ReadValueAsync(reader, index, maximumTextLength, limit.Token));
                rows.Add(row);
            }
            return factory.CreateResultSet(names, rows);
        }
        catch (Exception error) when (limit.IsCancellationRequested)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new TimeoutException("The query was too long.", error);
        }
        catch (NpgsqlException error)
        {
            throw new InvalidOperationException(GetMessage(error), error);
        }
    }

    private static async Task<string> ReadValueAsync(NpgsqlDataReader reader, int index, int maximumTextLength, CancellationToken cancellationToken)
    {
        using var text = await reader.GetTextReaderAsync(index, cancellationToken);
        var isBinary = reader.GetDataTypeName(index) == "bytea";
        var buffer = new char[isBinary ? 81920 : maximumTextLength + 1];
        if (!isBinary)
        {
            var length = await text.ReadBlockAsync(buffer, cancellationToken);
            return length <= maximumTextLength ? new string(buffer, 0, length) : $"{new string(buffer, 0, maximumTextLength)}…";
        }

        // Two characters for each byte, after "\x".
        long count = 0;
        while (await text.ReadAsync(buffer, cancellationToken) is > 0 and var read)
            count += read;
        return $"Binary, {(count - 2) / 2} bytes";
    }

    // The message of PostgreSQL can contain a value of the database, for example after a failed conversion, so it is not repeated.
    private static string GetMessage(NpgsqlException error) => error.SqlState switch
    {
        PostgresErrorCodes.UndefinedTable => "The database no longer contains this table or view. Read the structure of the database again.",
        PostgresErrorCodes.InsufficientPrivilege => "This user does not have the permission to read these data.",
        PostgresErrorCodes.ReadOnlySqlTransaction => "This view changes data when it is read, and the application refuses it.",
        PostgresErrorCodes.ObjectNotInPrerequisiteState => "This materialized view does not contain its rows yet. The database must refresh it first.",
        null => "The connection to the server was lost.",
        var code => $"PostgreSQL could not read the data (error {code})."
    };
}
