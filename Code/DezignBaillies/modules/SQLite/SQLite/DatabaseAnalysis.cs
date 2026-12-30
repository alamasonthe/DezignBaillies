using System.Text.Json;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Structure;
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
                SELECT l.name, l.type = 'virtual', l.wr, l.strict, s.sql FROM pragma_table_list l
                LEFT JOIN main.sqlite_schema s ON s.type = 'table' AND s.name = l.name
                WHERE l.schema = 'main' AND l.type IN ('table', 'virtual')
                  AND l.name NOT GLOB 'sqlite_*'
                ORDER BY l.name
                """;
            var tables = new Dictionary<string, ITable>(StringComparer.OrdinalIgnoreCase);
            var texts = new Dictionary<ITable, TableText?>();
            using (var reader = await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    var name = reader.GetString(0);
                    var table = _factory.CreateTable("main", name, [], null, []);
                    tables.Add(name, table);
                    var sql = reader.IsDBNull(4) ? "" : reader.GetString(4);
                    if (reader.GetBoolean(1))
                    {
                        Add(table, PropertyNames.VirtualTable, GetModule(sql), true);
                        continue;
                    }

                    texts.Add(table, TableText.Read(sql));
                    Add(table, PropertyNames.IsWithoutRowId, GetText(reader.GetBoolean(2)));
                    Add(table, PropertyNames.IsStrict, GetText(reader.GetBoolean(3)));
                }
            }

            command.Parameters.Add("$name", SqliteType.Text);
            foreach (var table in tables.Values)
                ReadColumns(command, table);
            foreach (var table in tables.Values)
                ReadForeignKeys(command, table, tables, texts.GetValueOrDefault(table));
            foreach (var (table, text) in texts)
                AddTextDetails(table, text);
            var hasUnknownExpressions = tables.Values.SelectMany(table => table.Columns).Any(column => column is { IsComputed: true, ComputedExpression: null });
            foreach (var table in tables.Values)
                ReadIndexes(command, table);
            var views = ReadViews(command, tables);
            var hasUnknownTriggers = ReadTriggers(command, tables, views);
            var hasUnknownTexts = texts.Values.Any(text => text is null);

            await transaction.CommitAsync();
            var schema = _factory.CreateSchema(null, "main", tables.Values.ToList(), views, [], []);
            var structure = _factory.CreateDatabaseStructure([schema]);
            foreach (var kind in Enum.GetValues<StructureKindEnum>())
                structure.Readings.Add(kind, _factory.CreateStructureReading(ReadingStateEnum.Complete, null));
            if (hasUnknownExpressions)
                structure.Readings[StructureKindEnum.ComputedColumns] = _factory.CreateStructureReading(ReadingStateEnum.Partial,
                    "SQLite gives the calculation of a column only inside the SQL text of its table, and some of these texts are not recognized.");
            if (hasUnknownTriggers)
                structure.Readings[StructureKindEnum.Triggers] = _factory.CreateStructureReading(ReadingStateEnum.Partial,
                    "The moment and the events of some triggers are not recognized in their SQL text.");
            if (hasUnknownTexts)
            {
                foreach (var kind in new[] { StructureKindEnum.CheckConstraints, StructureKindEnum.SpecificProperties })
                    structure.Readings[kind] = _factory.CreateStructureReading(ReadingStateEnum.Partial,
                        "SQLite gives some details only inside the SQL text of their table, and some of these texts are not recognized.");
            }
            return structure;
        }

        private void AddTextDetails(ITable table, TableText? text)
        {
            if (text is null)
                return;

            foreach (var (name, expression) in text.Checks)
                table.CheckConstraints.Add(_factory.CreateCheckConstraint(name, expression));
            foreach (var column in table.Columns.Where(column => column.IsComputed))
                column.ComputedExpression = text.Calculations.TryGetValue(column.Name, out var expression) ? expression : null;
            foreach (var conflicts in text.Conflicts.GroupBy(conflict => conflict.ColumnName, conflict => conflict.Action))
                Add(FindColumn(table, conflicts.Key) ?? (ISpecificDetails)table, PropertyNames.OnConflict, string.Join(", ", conflicts.Order(StringComparer.Ordinal)));
        }

        private void Add(ISpecificDetails owner, string name, string value, bool isSql = false)
        {
            var property = _factory.CreateSpecificProperty(name, value);
            property.IsSql = isSql;
            owner.SpecificProperties.Add(property);
        }

        private static string GetText(bool value) => value ? "Yes" : "No";

        // For example "fts5(Title, Body)", after CREATE VIRTUAL TABLE, the name and USING.
        private static string GetModule(string sql)
        {
            var word = SqlWords.Read(sql).FirstOrDefault(word => string.Equals(word.Text, "USING", StringComparison.OrdinalIgnoreCase));
            return word.Text is null ? sql : sql[(word.Start + word.Text.Length)..].Trim();
        }

        private void ReadIndexes(SqliteCommand command, ITable table)
        {
            // SQLite gives the last index first. The origin is "c" for CREATE INDEX, "u" for a unique constraint and "pk" for the key.
            command.Parameters["$name"].Value = table.Name;
            command.CommandText = """
                SELECT i.name, i."unique", i.origin, i.partial, s.sql
                FROM pragma_index_list($name, 'main') i LEFT JOIN main.sqlite_schema s ON s.type = 'index' AND s.name = i.name
                WHERE i.origin IN ('c', 'u') ORDER BY i.seq DESC
                """;
            var rows = new List<(string Name, bool IsUnique, bool IsConstraint, bool IsFiltered, string? Definition)>();
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                    rows.Add((reader.GetString(0), reader.GetBoolean(1), reader.GetString(2) == "u", reader.GetBoolean(3), reader.IsDBNull(4) ? null : reader.GetString(4)));
            }

            foreach (var row in rows)
            {
                var columns = ReadIndexColumns(command, table, row.Name);
                if (row.IsConstraint)
                {
                    // The name of this index is internal, and the one of the constraint is not given.
                    table.UniqueConstraints.Add(_factory.CreateUniqueConstraint(null, columns.Select(column => column.Column).OfType<IColumn>().ToList()));
                    continue;
                }

                var index = _factory.CreateIndex(row.Name, row.IsUnique, columns);
                index.IsFiltered = row.IsFiltered;
                index.Definition = row.Definition;
                table.Indexes.Add(index);
            }
        }

        private IList<IIndexColumn> ReadIndexColumns(SqliteCommand command, ITable table, string indexName)
        {
            // An expression has no name. Its text is only in the definition of the index.
            command.Parameters["$name"].Value = indexName;
            command.CommandText = "SELECT name, \"desc\" FROM pragma_index_xinfo($name, 'main') WHERE key = 1 ORDER BY seqno";
            using var reader = command.ExecuteReader();
            var columns = new List<IIndexColumn>();
            while (reader.Read())
                columns.Add(_factory.CreateIndexColumn(reader.IsDBNull(0) ? null : FindColumn(table, reader.GetString(0)), null, reader.GetBoolean(1)));
            return columns;
        }

        // Returns true when the start of a trigger is not recognized.
        private bool ReadTriggers(SqliteCommand command, Dictionary<string, ITable> tables, IList<IView> views)
        {
            command.CommandText = "SELECT name, tbl_name, sql FROM main.sqlite_schema WHERE type = 'trigger' ORDER BY name";
            using var reader = command.ExecuteReader();
            var hasUnknown = false;
            while (reader.Read())
            {
                var ownerName = reader.GetString(1);
                var owner = tables.TryGetValue(ownerName, out var table) ? table.Triggers
                    : views.SingleOrDefault(view => string.Equals(view.Name, ownerName, StringComparison.OrdinalIgnoreCase))?.Triggers;
                if (owner is null)
                    continue;

                var header = TriggerHeader.Read(reader.GetString(2));
                hasUnknown |= header is null;
                owner.Add(_factory.CreateTrigger(reader.GetString(0), header?.Timing, header is { } known ? [known.Event] : [], reader.GetString(2)));
            }

            return hasUnknown;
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
                        (SELECT 1 FROM pragma_index_list($name, 'main') WHERE origin = 'pk')), dflt_value, hidden IN (2, 3), hidden = 3
                FROM pragma_table_xinfo($name, 'main') WHERE hidden <> 1 ORDER BY cid
                """;
            using var reader = command.ExecuteReader();
            var key = new SortedDictionary<int, IColumn>();
            while (reader.Read())
            {
                var column = _factory.CreateColumn(reader.GetString(0), reader.GetString(1), !reader.GetBoolean(3));
                column.DefaultExpression = reader.IsDBNull(4) ? null : reader.GetString(4);
                column.IsComputed = reader.GetBoolean(5);
                table.Columns.Add(column);
                if (column.IsComputed)
                    Add(column, PropertyNames.IsStored, GetText(reader.GetBoolean(6)));
                if (raw.sqlite3_table_column_metadata(command.Connection!.Handle, "main", table.Name, column.Name, out _, out var collation, out _, out _, out _) == raw.SQLITE_OK
                    && collation is not null && !string.Equals(collation, "BINARY", StringComparison.OrdinalIgnoreCase))
                    Add(column, PropertyNames.Collation, collation);
                var position = reader.GetInt32(2);
                if (position > 0)
                    key.Add(position, column);
            }

            // Only a key of one column can have AUTOINCREMENT. No pragma gives it, but the library of SQLite does.
            if (key.Count == 1)
                key[1].IsAutoIncrement = raw.sqlite3_table_column_metadata(command.Connection!.Handle, "main", table.Name, key[1].Name,
                    out _, out _, out _, out _, out var isAutoIncrement) == raw.SQLITE_OK && isAutoIncrement != 0;
            if (key.Count > 0)
                table.PrimaryKey = _factory.CreatePrimaryKey(null, key.Values.ToList());
        }

        private void ReadForeignKeys(SqliteCommand command, ITable table, Dictionary<string, ITable> tables, TableText? text)
        {
            command.Parameters["$name"].Value = table.Name;
            command.CommandText = """
                SELECT id, seq, "table", "from", "to", on_delete, on_update
                FROM pragma_foreign_key_list($name, 'main') ORDER BY id, seq
                """;
            var rows = new List<(int Id, string Table, string Source, string? Target, string DeleteAction, string UpdateAction)>();
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                    rows.Add((reader.GetInt32(0), reader.GetString(2), reader.GetString(3),
                        reader.IsDBNull(4) ? null : reader.GetString(4), reader.GetString(5), reader.GetString(6)));
            }

            var foreignKeys = rows.GroupBy(row => row.Id).ToList();
            foreach (var foreignKey in foreignKeys)
            {
                // SQLite exposes a constraint number, not its declared name.
                var name = $"FK_{table.Name}_{foreignKey.Key}";
                var targetName = foreignKey.First().Table;
                var links = foreignKey.Select(row => (row.Source, row.Target)).ToList();
                if (tables.TryGetValue(targetName, out var target) && GetColumnPairs(table, target, links) is { } pairs)
                {
                    var key = _factory.CreateForeignKey(name, target, pairs);
                    key.IsNameGenerated = true;
                    key.DeleteAction = GetAction(foreignKey.First().DeleteAction);
                    key.UpdateAction = GetAction(foreignKey.First().UpdateAction);
                    table.ForeignKeys.Add(key);

                    // SQLite gives the last foreign key of the text first.
                    if (text?.DeferredForeignKeys.Count == foreignKeys.Count)
                        Add(key, PropertyNames.IsDeferred, text.DeferredForeignKeys[^(foreignKey.Key + 1)] ? "Yes, at the end of the transaction by default" : "No");
                }
                else
                {
                    _logger.Log(LogLevelEnum.Warning,
                        $"Foreign key {foreignKey.Key} of table '{table.Name}' ignored: table '{targetName}' or its key does not exist.");
                }
            }
        }

        private static ReferentialActionEnum GetAction(string action) => action switch
        {
            "RESTRICT" => ReferentialActionEnum.Restrict,
            "CASCADE" => ReferentialActionEnum.Cascade,
            "SET NULL" => ReferentialActionEnum.SetNull,
            "SET DEFAULT" => ReferentialActionEnum.SetDefault,
            _ => ReferentialActionEnum.NoAction
        };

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
