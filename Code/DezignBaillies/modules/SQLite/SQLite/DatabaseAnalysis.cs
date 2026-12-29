using System.Text.Json;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace SQLite
{
    public class DatabaseAnalysis : IDatabaseAnalysis
    {
        private IEntityFactory _factory;
        private ILogger _logger;

        public DatabaseAnalysis(IEntityFactory factory, ILogger logger)
        {
            _factory = factory;
            _logger = logger;
        }

        // The pages belong to the entry point of each interface technology.
        public IConnectionPage? GetConnectionPage(string connectionSettingsJson, IDatabaseNaming naming) => null;

        public object? GetSettingsPage(string settingsJson) => null;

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
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false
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
            var views = ReadViews(command, tables);

            await transaction.CommitAsync();
            var schema = _factory.CreateSchema(null, "main", tables.Values.ToList(), views, [], []);
            return _factory.CreateDatabaseStructure([schema]);
        }

        private IList<IView> ReadViews(SqliteCommand command, Dictionary<string, ITable> tables)
        {
            var views = new List<IView>();
            command.CommandText = "SELECT name, sql FROM main.sqlite_schema WHERE type = 'view' ORDER BY name";
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                    views.Add(_factory.CreateView("main", reader.GetString(0), [], reader.GetString(1)));
            }

            foreach (var view in views)
            {
                // SQLite compiles the view, which fails when a table, a column or a function does not exist.
                try
                {
                    ReadViewColumns(command, view);
                    view.Dependencies = ReadViewDependencies(command, view, tables);
                }
                catch (SqliteException error) when (error.SqliteErrorCode == raw.SQLITE_ERROR)
                {
                    view.DependenciesError = error.Message;
                    _logger.Log(LogLevelEnum.Warning, $"The columns and the tables of view '{view.Name}' cannot be read: {error.Message}");
                }
            }

            return views;
        }

        private void ReadViewColumns(SqliteCommand command, IView view)
        {
            command.Parameters["$name"].Value = view.Name;
            command.CommandText = "SELECT name, type, \"notnull\" FROM pragma_table_xinfo($name, 'main') ORDER BY cid";
            using var reader = command.ExecuteReader();
            while (reader.Read())
                view.Columns.Add(_factory.CreateColumn(reader.GetString(0), reader.GetString(1), !reader.GetBoolean(2)));
        }

        // SQLite has no catalog of dependencies. While it prepares a query, it asks for the permission to read each column of each table.
        // The query is never executed. The tables read through other views are included, so these views are not listed.
        private IDependencies ReadViewDependencies(SqliteCommand command, IView view, Dictionary<string, ITable> tables)
        {
            var names = new List<(string Table, string Column)>();
            int Authorize(object data, int action, utf8z name, utf8z column, utf8z database, utf8z source)
            {
                if (action == raw.SQLITE_READ)
                    names.Add((name.utf8_to_string(), column.utf8_to_string() ?? ""));
                return raw.SQLITE_OK;
            }

            var connection = command.Connection!.Handle;
            raw.sqlite3_set_authorizer(connection, Authorize, null);
            try
            {
                command.CommandText = $"SELECT * FROM main.\"{view.Name.Replace("\"", "\"\"")}\"";
                command.Prepare();
            }
            finally
            {
                raw.sqlite3_set_authorizer(connection, (delegate_authorizer?)null, null);
            }

            // The view itself, the system tables and the functions that return a table are not in this list.
            var used = names.ToLookup(name => tables.GetValueOrDefault(name.Table), name => name.Column);
            var dependencies = _factory.CreateDependencies(used.Select(table => table.Key).OfType<ITable>().ToList(), [], [], []);

            // A table that is only counted has no column. A hidden row number is not a column of the structure.
            foreach (var table in dependencies.Tables)
                dependencies.UsedColumns.Add(table, table.Columns.Where(column => used[table].Contains(column.Name, StringComparer.OrdinalIgnoreCase)).ToList());
            return dependencies;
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
            var rows = new List<(int Id, string Table, string Source, string? Target)>();
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                    rows.Add((reader.GetInt32(0), reader.GetString(2), reader.GetString(3),
                        reader.IsDBNull(4) ? null : reader.GetString(4)));
            }

            foreach (var foreignKey in rows.GroupBy(row => row.Id))
            {
                // SQLite exposes a constraint number, not its declared name.
                var name = $"FK_{table.Name}_{foreignKey.Key}";
                var targetName = foreignKey.First().Table;
                var links = foreignKey.Select(row => (row.Source, row.Target)).ToList();
                if (tables.TryGetValue(targetName, out var target) && GetColumnPairs(table, target, links) is { } pairs)
                    table.ForeignKeys.Add(_factory.CreateForeignKey(name, target, pairs));
                else
                    _logger.Log(LogLevelEnum.Warning,
                        $"Foreign key {foreignKey.Key} of table '{table.Name}' ignored: table '{targetName}' or its key does not exist.");
            }
        }

        // Returns null when a column does not exist, because SQLite does not check the foreign keys that it stores.
        private static IList<(IColumn, IColumn)>? GetColumnPairs(ITable table, ITable target,
            IList<(string Source, string? Target)> links)
        {
            var pairs = new List<(IColumn, IColumn)>();
            foreach (var (position, link) in links.Index())
            {
                var source = FindColumn(table, link.Source);
                var referenced = link.Target is null
                    ? target.PrimaryKey?.Columns.ElementAtOrDefault(position)
                    : FindColumn(target, link.Target);
                if (source is null || referenced is null)
                    return null;

                pairs.Add((source, referenced));
            }
            return pairs;
        }

        private static IColumn? FindColumn(ITable table, string name) =>
            table.Columns.SingleOrDefault(column => string.Equals(column.Name, name, StringComparison.OrdinalIgnoreCase));
    }
}
