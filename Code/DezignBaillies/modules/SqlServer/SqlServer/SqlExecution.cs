using System.Data;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Sql;
using Microsoft.Data.SqlClient;

namespace SqlServer;

/// <summary>Reads rows from SQL Server. SQL Server has no read-only transaction, so only the text of the query guarantees that nothing changes.</summary>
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
            await using var command = connection.CreateCommand();
            command.CommandText = query;

            // The token already limits the duration.
            command.CommandTimeout = 0;

            // The values are read piece by piece, so a very large one never fills the memory.
            await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SequentialAccess, limit.Token);
            var values = new ValueReader(reader, maximumTextLength);
            var names = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToList();
            var rows = new List<IList<string?>>();
            while (await reader.ReadAsync(limit.Token))
            {
                var row = new List<string?>();
                for (var index = 0; index < names.Count; index++)
                    row.Add(await values.ReadAsync(index, limit.Token));
                rows.Add(row);
            }
            return factory.CreateResultSet(names, rows);
        }
        catch (Exception error) when (limit.IsCancellationRequested)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new TimeoutException("The query was too long.", error);
        }
        catch (SqlException error)
        {
            throw new InvalidOperationException(GetMessage(error), error);
        }
    }

    // The message of SQL Server can contain a value of the database, for example after a failed conversion, so it is not repeated.
    private static string GetMessage(SqlException error)
    {
        var unknownObject = 208;
        var permissionDenied = 229;
        var columnPermissionDenied = 230;
        if (error.Number == unknownObject)
            return "The database no longer contains this table or view, or something that it uses. Read the structure of the database again.";
        if (error.Number == permissionDenied || error.Number == columnPermissionDenied)
            return "This login does not have the permission to read these data.";

        return $"SQL Server could not read the data (error {error.Number}).";
    }
}
