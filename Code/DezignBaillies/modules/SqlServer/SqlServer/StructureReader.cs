using DezignBaillies.Contracts;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using Microsoft.Data.SqlClient;

namespace SqlServer;

/// <summary>Reads the structure in the catalog of the database, with one query for each kind of object.</summary>
internal class StructureReader(SqlConnection connection, IEntityFactory factory, ILogger logger)
{
    private IDictionary<int, ITable> Tables { get; set; } = new Dictionary<int, ITable>();
    private IDictionary<(int TableId, int ColumnId), IColumn> Columns { get; set; } = new Dictionary<(int, int), IColumn>();

    internal async Task<IDatabaseStructure> ReadAsync()
    {
        await CheckPermissionAsync();
        await ReadTablesAsync();
        await ReadColumnsAsync();
        await ReadPrimaryKeysAsync();
        await ReadForeignKeysAsync();

        var schemas = Tables.Values
            .GroupBy(table => table.SchemaName)
            .Select(tables => factory.CreateSchema(null, tables.Key, tables.ToList()))
            .ToList();
        return factory.CreateDatabaseStructure(schemas);
    }

    // SQL Server hides the objects that the login is not allowed to see, without any error.
    private Task CheckPermissionAsync()
    {
        return ReadAsync("SELECT HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'VIEW DEFINITION')", row =>
        {
            if (row.IsDBNull(0) || row.GetInt32(0) == 0)
                logger.Log(LogLevelEnum.Warning,
                    $"The login does not have the VIEW DEFINITION permission on the database '{connection.Database}'. Some tables or links may be missing.");
        });
    }

    private Task ReadTablesAsync()
    {
        // The tools of SQL Server mark their own tables, for example "sysdiagrams", with an extended property.
        var query = """
            SELECT t.object_id, s.name, t.name
            FROM sys.tables t JOIN sys.schemas s ON s.schema_id = t.schema_id
            WHERE t.is_ms_shipped = 0 AND NOT EXISTS
                (SELECT 1 FROM sys.extended_properties p
                 WHERE p.class = 1 AND p.major_id = t.object_id AND p.minor_id = 0
                   AND p.name = 'microsoft_database_tools_support')
            ORDER BY s.name, t.name
            """;
        return ReadAsync(query, row =>
            Tables.Add(row.GetInt32(0), factory.CreateTable(row.GetString(1), row.GetString(2), [], null, [])));
    }

    private Task ReadColumnsAsync()
    {
        // The name of a user-defined type is hidden without permission. Its base type is then shown.
        var query = """
            SELECT c.object_id, c.column_id, c.name,
                COALESCE(TYPE_NAME(c.user_type_id), TYPE_NAME(c.system_type_id), 'unknown'),
                CAST(c.max_length AS int), CAST(c.precision AS int), CAST(c.scale AS int), c.is_nullable
            FROM sys.columns c JOIN sys.tables t ON t.object_id = c.object_id
            ORDER BY c.object_id, c.column_id
            """;
        return ReadAsync(query, row =>
        {
            if (!Tables.TryGetValue(row.GetInt32(0), out var table))
                return;

            var type = ColumnTypeText.Create(row.GetString(3), row.GetInt32(4), row.GetInt32(5), row.GetInt32(6));
            var column = factory.CreateColumn(row.GetString(2), type, row.GetBoolean(7));
            table.Columns.Add(column);
            Columns.Add((row.GetInt32(0), row.GetInt32(1)), column);
        });
    }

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
