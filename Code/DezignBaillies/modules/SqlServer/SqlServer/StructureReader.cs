using DezignBaillies.Contracts;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using Microsoft.Data.SqlClient;

namespace SqlServer;

/// <summary>Reads the structure in the catalog of the database, with one query for each kind of object.</summary>
internal class StructureReader(SqlConnection connection, IEntityFactory factory, ILogger logger)
{
    private IDictionary<int, ITable> Tables { get; set; } = new Dictionary<int, ITable>();
    private IDictionary<int, IView> Views { get; set; } = new Dictionary<int, IView>();
    private IDictionary<int, IStoredProcedure> StoredProcedures { get; set; } = new Dictionary<int, IStoredProcedure>();
    private int UnreadableDefinitionCount { get; set; }

    // The tools of SQL Server mark their own objects, for example "sysdiagrams", with an extended property.
    private static string UserObjectCondition { get; set; } = """
        o.is_ms_shipped = 0 AND NOT EXISTS
            (SELECT 1 FROM sys.extended_properties p
             WHERE p.class = 1 AND p.major_id = o.object_id AND p.minor_id = 0
               AND p.name = 'microsoft_database_tools_support')
        """;

    // The name of a user-defined type is hidden without permission. Its base type is then shown.
    private static string GetTypeColumns(string alias) => $"""
        COALESCE(TYPE_NAME({alias}.user_type_id), TYPE_NAME({alias}.system_type_id), 'unknown'),
        CAST({alias}.max_length AS int), CAST({alias}.precision AS int), CAST({alias}.scale AS int)
        """;

    private IDictionary<(int TableId, int ColumnId), IColumn> Columns { get; set; } = new Dictionary<(int, int), IColumn>();

    internal async Task<IDatabaseStructure> ReadAsync()
    {
        await CheckPermissionAsync();
        await ReadTablesAsync();
        await ReadViewsAsync();
        await ReadColumnsAsync();
        await ReadPrimaryKeysAsync();
        await ReadForeignKeysAsync();
        await ReadStoredProceduresAsync();
        await ReadParametersAsync();
        ReportUnreadableDefinitions();

        return factory.CreateDatabaseStructure(CreateSchemas());
    }

    private IList<ISchema> CreateSchemas()
    {
        var tables = Tables.Values.ToLookup(table => table.SchemaName);
        var views = Views.Values.ToLookup(view => view.SchemaName);
        var storedProcedures = StoredProcedures.Values.ToLookup(procedure => procedure.SchemaName);

        return tables.Select(schema => schema.Key)
            .Union(views.Select(schema => schema.Key))
            .Union(storedProcedures.Select(schema => schema.Key))
            .Select(name => factory.CreateSchema(null, name,
                tables[name].ToList(), views[name].ToList(), storedProcedures[name].ToList()))
            .ToList();
    }

    // SQL Server hides the objects that the login is not allowed to see, without any error.
    private Task CheckPermissionAsync()
    {
        return ReadAsync("SELECT HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'VIEW DEFINITION')", row =>
        {
            if (row.IsDBNull(0) || row.GetInt32(0) == 0)
                logger.Log(LogLevelEnum.Warning,
                    $"The login does not have the VIEW DEFINITION permission on the database '{connection.Database}'. Some objects may be missing.");
        });
    }

    private Task ReadTablesAsync()
    {
        var query = $"""
            SELECT o.object_id, s.name, o.name
            FROM sys.tables o JOIN sys.schemas s ON s.schema_id = o.schema_id
            WHERE {UserObjectCondition}
            ORDER BY s.name, o.name
            """;
        return ReadAsync(query, row =>
            Tables.Add(row.GetInt32(0), factory.CreateTable(row.GetString(1), row.GetString(2), [], null, [])));
    }

    private Task ReadViewsAsync()
    {
        return ReadModulesAsync("sys.views", (id, schema, name, definition) =>
            Views.Add(id, factory.CreateView(schema, name, [], definition)));
    }

    // Only the number 1 of the numbered procedures, a deprecated feature, is in this catalog view.
    private Task ReadStoredProceduresAsync()
    {
        return ReadModulesAsync("sys.procedures", (id, schema, name, definition) =>
            StoredProcedures.Add(id, factory.CreateStoredProcedure(schema, name, [], definition)));
    }

    private Task ReadModulesAsync(string catalogView, Action<int, string, string, string?> add)
    {
        // A procedure written in .NET has no row in sys.sql_modules, because it has no SQL text.
        var query = $"""
            SELECT o.object_id, s.name, o.name, m.definition, m.object_id
            FROM {catalogView} o JOIN sys.schemas s ON s.schema_id = o.schema_id
            LEFT JOIN sys.sql_modules m ON m.object_id = o.object_id
            WHERE {UserObjectCondition}
            ORDER BY s.name, o.name
            """;
        return ReadAsync(query, row =>
        {
            var definition = row.IsDBNull(3) ? null : row.GetString(3);
            if (definition is null && !row.IsDBNull(4))
                UnreadableDefinitionCount++;

            add(row.GetInt32(0), row.GetString(1), row.GetString(2), definition);
        });
    }

    private void ReportUnreadableDefinitions()
    {
        if (UnreadableDefinitionCount > 0)
            logger.Log(LogLevelEnum.Warning,
                $"The SQL text of some views or stored procedures cannot be read ({UnreadableDefinitionCount}). It is encrypted, or the login does not have the VIEW DEFINITION permission.");
    }

    private Task ReadParametersAsync()
    {
        // SQL Server does not distinguish an output parameter from an input and output one.
        var query = $"""
            SELECT a.object_id, a.name, a.is_output, a.is_cursor_ref, {GetTypeColumns("a")}
            FROM sys.parameters a JOIN sys.procedures o ON o.object_id = a.object_id
            ORDER BY a.object_id, a.parameter_id
            """;
        return ReadAsync(query, row =>
        {
            if (!StoredProcedures.TryGetValue(row.GetInt32(0), out var procedure))
                return;

            var type = row.GetBoolean(3) ? "cursor" : ReadType(row, 4);
            var direction = row.GetBoolean(2) ? ParameterDirectionEnum.InputOutput : ParameterDirectionEnum.Input;
            procedure.Parameters.Add(factory.CreateProcedureParameter(row.GetString(1), type, direction));
        });
    }

    private Task ReadColumnsAsync()
    {
        var query = $"""
            SELECT c.object_id, c.column_id, c.name, c.is_nullable, {GetTypeColumns("c")}
            FROM sys.columns c JOIN sys.objects o ON o.object_id = c.object_id
            WHERE o.type IN ('U', 'V')
            ORDER BY c.object_id, c.column_id
            """;
        return ReadAsync(query, row =>
        {
            var id = row.GetInt32(0);
            var column = factory.CreateColumn(row.GetString(2), ReadType(row, 4), row.GetBoolean(3));
            if (Views.TryGetValue(id, out var view))
            {
                view.Columns.Add(column);
            }
            else if (Tables.TryGetValue(id, out var table))
            {
                table.Columns.Add(column);
                Columns.Add((id, row.GetInt32(1)), column);
            }
        });
    }

    private static string ReadType(SqlDataReader row, int index) =>
        ColumnTypeText.Create(row.GetString(index), row.GetInt32(index + 1), row.GetInt32(index + 2), row.GetInt32(index + 3));

    private async Task ReadPrimaryKeysAsync()
    {
        var query = """
            SELECT k.parent_object_id, k.name, c.column_id
            FROM sys.key_constraints k
            JOIN sys.index_columns c ON c.object_id = k.parent_object_id AND c.index_id = k.unique_index_id
            WHERE k.type = 'PK' AND c.key_ordinal > 0
            ORDER BY k.parent_object_id, c.key_ordinal
            """;
        await ReadAsync(query, row =>
        {
            if (!Columns.TryGetValue((row.GetInt32(0), row.GetInt32(2)), out var column))
                return;

            var table = Tables[row.GetInt32(0)];
            table.PrimaryKey ??= factory.CreatePrimaryKey(row.GetString(1), []);
            table.PrimaryKey.Columns.Add(column);
        });
    }

    private async Task ReadForeignKeysAsync()
    {
        var query = """
            SELECT f.object_id, f.name, f.parent_object_id, c.parent_column_id, f.referenced_object_id, c.referenced_column_id
            FROM sys.foreign_keys f
            JOIN sys.foreign_key_columns c ON c.constraint_object_id = f.object_id
            ORDER BY f.name, f.object_id, c.constraint_column_id
            """;
        var foreignKeys = new Dictionary<int, IForeignKey>();
        await ReadAsync(query, row =>
        {
            var name = row.GetString(1);
            if (!Columns.TryGetValue((row.GetInt32(2), row.GetInt32(3)), out var source))
                return;

            if (!Columns.TryGetValue((row.GetInt32(4), row.GetInt32(5)), out var referenced))
            {
                logger.Log(LogLevelEnum.Warning,
                    $"Foreign key '{name}' of table '{Tables[row.GetInt32(2)].Name}' ignored: the referenced table is not visible.");
                return;
            }

            if (!foreignKeys.TryGetValue(row.GetInt32(0), out var foreignKey))
            {
                foreignKey = factory.CreateForeignKey(name, Tables[row.GetInt32(4)], []);
                foreignKeys.Add(row.GetInt32(0), foreignKey);
                Tables[row.GetInt32(2)].ForeignKeys.Add(foreignKey);
            }
            foreignKey.ColumnPairs.Add((source, referenced));
        });
    }

    private async Task ReadAsync(string query, Action<SqlDataReader> readRow)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = query;
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            readRow(reader);
    }
}
