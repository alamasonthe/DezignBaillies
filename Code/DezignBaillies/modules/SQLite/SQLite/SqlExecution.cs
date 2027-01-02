using System.Globalization;
using System.Text.Json;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Sql;
using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace SQLite;

/// <summary>Reads rows from a SQLite file, which is open in read-only mode.</summary>
public class SqlExecution(IEntityFactory factory) : ISqlExecution
{
    // Time given to another program that is writing in the file.
    private static int LockTimeout { get; set; } = 10;

    public async Task<IResultSet> ReadAsync(string connectionSettingsJson, string query, int maximumTextLength, TimeSpan maximumDuration, CancellationToken cancellationToken)
    {
        var settings = GetSettings(connectionSettingsJson);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        try
        {
            await using var connection = DatabaseFile.CreateConnection(settings);
            await connection.OpenAsync(cancellationToken);
            limit.CancelAfter(maximumDuration);

            // This library works synchronously and ignores the token, so SQLite itself is interrupted.
            await using var interruption = limit.Token.Register(() => raw.sqlite3_interrupt(connection.Handle));
            await using var command = connection.CreateCommand();
            command.CommandText = query;
            command.CommandTimeout = LockTimeout;
            await using var reader = await command.ExecuteReaderAsync(limit.Token);
            var names = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToList();
            var rows = new List<IList<string?>>();
            while (await reader.ReadAsync(limit.Token))
                rows.Add(Enumerable.Range(0, names.Count).Select(index => ReadValue(reader, index, maximumTextLength)).ToList());

            limit.Token.ThrowIfCancellationRequested();
            return factory.CreateResultSet(names, rows);
        }
        catch (Exception error) when (limit.IsCancellationRequested)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new TimeoutException("The query was too long.", error);
        }
        catch (SqliteException error)
        {
            throw new InvalidOperationException(GetMessage(error), error);
        }
    }

    private static ConnectionSettings GetSettings(string json)
    {
        try
        {
            if (json.ToConnectionSettings() is { DatabaseFilePath: { } path } settings && !string.IsNullOrWhiteSpace(path))
                return settings;
        }
        catch (JsonException)
        {
            // The original error is left out, because it could show a part of the settings.
        }
        throw new InvalidOperationException("Invalid SQLite connection settings.");
    }

    // In SQLite, each value has its own type, whatever the type of its column.
    private static string? ReadValue(SqliteDataReader reader, int index, int maximumTextLength) => raw.sqlite3_column_type(reader.Handle, index) switch
    {
        raw.SQLITE_NULL => null,
        raw.SQLITE_INTEGER => reader.GetInt64(index).ToString(CultureInfo.InvariantCulture),
        raw.SQLITE_FLOAT => reader.GetDouble(index).ToString(CultureInfo.InvariantCulture),
        raw.SQLITE_BLOB => $"Binary, {raw.sqlite3_column_bytes(reader.Handle, index)} bytes",
        _ => Cut(reader.GetString(index), maximumTextLength)
    };

    private static string Cut(string text, int maximumLength) => text.Length <= maximumLength ? text : $"{text[..maximumLength]}…";

    // The message of SQLite can contain a value of the database, so it is not repeated.
    private static string GetMessage(SqliteException error) => error.SqliteErrorCode switch
    {
        raw.SQLITE_CANTOPEN => "The database file cannot be opened. Check that it still exists and that you can read it.",
        raw.SQLITE_BUSY or raw.SQLITE_LOCKED => "Another program is using the database file. Try again later.",
        raw.SQLITE_NOTADB or raw.SQLITE_CORRUPT => "The file is damaged, or it is not a SQLite database.",
        _ => $"SQLite could not read the data (error {error.SqliteExtendedErrorCode}). If the database was changed, read its structure again."
    };
}
