using System.Text.Json;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using Microsoft.Data.Sqlite;

namespace SQLite
{
    public class DatabaseAnalysis : IDatabaseAnalysis
    {
        private IEntityFactory _factory;

        public DatabaseAnalysis(IEntityFactory factory)
        {
            _factory = factory;
        }

        public IConnectionPage? GetConnectionPage(InterfaceTypeEnum interfaceType, string connectionSettingsJson)
        {
            if (interfaceType != InterfaceTypeEnum.Wpf)
                return null;

            var settings = JsonSerializer.Deserialize<ConnectionSettings>(connectionSettingsJson)
                ?? throw new JsonException("Invalid SQLite connection settings.");

            return new SQLiteWPF.Connection(settings, settings.ToJson, () => TestSettingsAsync(settings));
        }

        private Task<(bool Success, string? ErrorMessage)> TestSettingsAsync(ConnectionSettings settings)
        {
            var json = settings.ToJson();
            // SQLite opens files synchronously, so a slow drive would freeze the page.
            return Task.Run(() => TryConnectionAsync(json));
        }

        public object? GetSettingsPage(InterfaceTypeEnum interfaceType, string settingsJson)
        {
            return null;
        }

        public async Task<(bool Success, string? ErrorMessage)> TryConnectionAsync(string connectionSettingsJson)
        {
            ConnectionSettings? settings;
            try
            {
                settings = string.IsNullOrWhiteSpace(connectionSettingsJson)
                    ? null
                    : JsonSerializer.Deserialize<ConnectionSettings>(connectionSettingsJson);
            }
            catch (JsonException)
            {
                return (false, "Invalid SQLite connection settings.");
            }

            if (string.IsNullOrWhiteSpace(settings?.DatabaseFilePath))
                return (false, "A SQLite database file path is required.");

            try
            {
                var builder = new SqliteConnectionStringBuilder
                {
                    DataSource = settings.DatabaseFilePath,
                    Mode = SqliteOpenMode.ReadOnly,
                    Pooling = false
                };
                using var connection = new SqliteConnection(builder.ConnectionString);
                await connection.OpenAsync();
                // Opening a file alone does not verify its SQLite format.
                using var command = connection.CreateCommand();
                command.CommandText = "SELECT 1 FROM sqlite_schema LIMIT 1";
                await command.ExecuteScalarAsync();
                return (true, null);
            }
            catch (ArgumentException)
            {
                return (false, "Invalid SQLite database file path.");
            }
            catch (Exception error) when (error is SqliteException or IOException or UnauthorizedAccessException)
            {
                return (false, error.Message);
            }
        }

        public string CreateConnectionSettings() => new ConnectionSettings().ToJson();

        public async Task<IDatabaseStructure> ExtractStructureAsync(string connectionSettingsJson)
        {
            var settings = JsonSerializer.Deserialize<ConnectionSettings>(connectionSettingsJson);
            if (string.IsNullOrWhiteSpace(settings?.DatabaseFilePath))
                throw new InvalidDataException("A SQLite database file path is required.");

            var builder = new SqliteConnectionStringBuilder
            {
                DataSource = settings.DatabaseFilePath,
                Mode = SqliteOpenMode.ReadOnly
            };

            using var connection = new SqliteConnection(builder.ConnectionString);
            await connection.OpenAsync();
            using var transaction = connection.BeginTransaction(deferred: true);
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                SELECT name FROM pragma_table_list
                WHERE schema = 'main' AND type IN ('table', 'virtual')
                  AND name NOT GLOB 'sqlite_*'
                ORDER BY name
                """;
            var tables = new Dictionary<string, ITable>(StringComparer.OrdinalIgnoreCase);
            using (var reader = await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    var name = reader.GetString(0);
                    tables.Add(name, _factory.CreateTable("main", name, [], null, []));
                }
            }

            command.Parameters.Add("$name", SqliteType.Text);
            foreach (var table in tables.Values)
                ReadColumns(command, table);
            foreach (var table in tables.Values)
                ReadForeignKeys(command, table, tables);

            await transaction.CommitAsync();
            var schema = _factory.CreateSchema(null, "main", tables.Values.ToList());
            return _factory.CreateDatabaseStructure([schema]);
        }

        private void ReadColumns(SqliteCommand command, ITable table)
        {
            command.Parameters["$name"].Value = table.Name;
            // A rowid alias is non-null even when SQLite reports notnull = 0.
            command.CommandText = """
                SELECT name, type, pk, "notnull" OR
                    (pk > 0 AND upper(type) = 'INTEGER' AND NOT EXISTS
                        (SELECT 1 FROM pragma_index_list($name, 'main') WHERE origin = 'pk'))
                FROM pragma_table_xinfo($name, 'main') WHERE hidden <> 1 ORDER BY cid
                """;
            using var reader = command.ExecuteReader();
            var key = new SortedDictionary<int, IColumn>();
            while (reader.Read())
            {
                var column = _factory.CreateColumn(reader.GetString(0), reader.GetString(1), !reader.GetBoolean(3));
                table.Columns.Add(column);
                var position = reader.GetInt32(2);
                if (position > 0)
                    key.Add(position, column);
            }
            if (key.Count > 0)
                table.PrimaryKey = _factory.CreatePrimaryKey(null, key.Values.ToList());
        }

        private void ReadForeignKeys(SqliteCommand command, ITable table, Dictionary<string, ITable> tables)
        {
            command.Parameters["$name"].Value = table.Name;
            command.CommandText = """
                SELECT id, seq, "table", "from", "to"
                FROM pragma_foreign_key_list($name, 'main') ORDER BY id, seq
                """;
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var position = reader.GetInt32(1);
                var target = tables[reader.GetString(2)];
                if (position == 0)
                {
                    // SQLite exposes a constraint number, not its declared name.
                    var name = $"FK_{table.Name}_{reader.GetInt32(0)}";
                    table.ForeignKeys.Add(_factory.CreateForeignKey(name, target, []));
                }
                var sourceColumn = FindColumn(table, reader.GetString(3));
                var targetColumn = reader.IsDBNull(4)
                    ? target.PrimaryKey?.Columns[position]
                        ?? throw new InvalidDataException($"Missing primary key on '{target.Name}'.")
                    : FindColumn(target, reader.GetString(4));
                table.ForeignKeys[^1].ColumnPairs.Add((sourceColumn, targetColumn));
            }
        }

        private static IColumn FindColumn(ITable table, string name) =>
            table.Columns.Single(column => string.Equals(column.Name, name, StringComparison.OrdinalIgnoreCase));
    }
}
