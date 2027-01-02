using System.Globalization;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Structure;
using Microsoft.Data.SqlClient;

namespace SqlServer;

/// <summary>Reads the objects that the domain does not describe. Nothing here changes when the database is only used.</summary>
/// <param name="hiddenReason">Why SQL Server may hide some objects, or null.</param>
internal class SpecificDatabaseObjectReader(SqlConnection connection, IEntityFactory factory, string? hiddenReason)
{
    internal async Task ReadAsync(IDatabaseStructure structure)
    {
        Add(structure, SpecificDatabaseObjectTypeNames.Sequence, "Sequences", await ReadSequencesAsync());
        Add(structure, SpecificDatabaseObjectTypeNames.Synonym, "Synonyms", await ReadSynonymsAsync());
        Add(structure, SpecificDatabaseObjectTypeNames.Type, "Types", [.. await ReadAliasTypesAsync(), .. await ReadTableTypesAsync()]);
        Add(structure, SpecificDatabaseObjectTypeNames.DatabaseTrigger, "Database triggers", await ReadDatabaseTriggersAsync());
        Add(structure, SpecificDatabaseObjectTypeNames.PartitionFunction, "Partition functions", await ReadPartitionFunctionsAsync());
        Add(structure, SpecificDatabaseObjectTypeNames.PartitionScheme, "Partition schemes", await ReadPartitionSchemesAsync());
    }

    private void Add(IDatabaseStructure structure, string type, string pluralName, IList<ISpecificDatabaseObject> objects)
    {
        var hiddenCount = objects.Count(item => !item.IsDefinitionReadable);
        var reason = hiddenReason ?? (hiddenCount == 0 ? null : $"SQL Server does not give the text of some of them ({hiddenCount}).");
        structure.SpecificDatabaseObjectReadings.Add(factory.CreateSpecificDatabaseObjectReading(type, pluralName, reason is null ? ReadingStateEnum.Complete : ReadingStateEnum.Partial, reason));
        foreach (var item in objects)
            structure.SpecificDatabaseObjects.Add(item);
    }

    private ISpecificDatabaseObject Create(string type, string? schemaName, string name, params IList<ISpecificDatabaseObjectProperty> properties) =>
        factory.CreateSpecificDatabaseObject(type, schemaName, name, properties, null);

    private ISpecificDatabaseObjectProperty CreateProperty(string name, string? value) => factory.CreateSpecificDatabaseObjectProperty(name, value);

    private ISpecificDatabaseObjectProperty CreateSql(string name, string? value)
    {
        var property = CreateProperty(name, value);
        property.IsSql = true;
        return property;
    }

    // Several rows can complete the same property, because an object cannot have two properties with the same name.
    private void AddOrComplete(ISpecificDatabaseObject owner, string name, string? value)
    {
        var property = owner.Properties.FirstOrDefault(item => item.Name == name);
        if (property is null)
        {
            property = CreateSql(name, value);
            owner.Properties.Add(property);
        }
        else
            property.Value += $"; {value}";
        property.IsReadable &= value is not null;
    }

    private static string GetText(bool value) => value ? "Yes" : "No";

    #region Sequences and synonyms

    private Task<IList<ISpecificDatabaseObject>> ReadSequencesAsync()
    {
        // The current value changes each time a number is taken, so it is not read.
        var query = $"""
            SELECT SCHEMA_NAME(q.schema_id), q.name, {ColumnTypeText.GetColumns("q")},
                CONVERT(nvarchar(50), q.start_value), CONVERT(nvarchar(50), q.increment), CONVERT(nvarchar(50), q.minimum_value),
                CONVERT(nvarchar(50), q.maximum_value), q.is_cycling, q.is_cached, q.cache_size
            FROM (SELECT *, CAST(0 AS int) AS max_length FROM sys.sequences WHERE is_ms_shipped = 0) q
            ORDER BY SCHEMA_NAME(q.schema_id), q.name
            """;
        return ReadAsync(query, row =>
        {
            // SQL Server replaces the first value when the sequence is restarted.
            var start = CreateProperty(PropertyNames.Start, row.GetString(6));
            start.IsMinor = true;
            var cache = CreateProperty(PropertyNames.Cache, !row.GetBoolean(11) ? "No" : row.IsDBNull(12) ? PropertyNames.DefaultSize : row.GetInt32(12).ToString(CultureInfo.InvariantCulture));
            cache.IsMinor = true;
            return Create(SpecificDatabaseObjectTypeNames.Sequence, row.GetString(0), row.GetString(1),
                CreateProperty(PropertyNames.DataType, ColumnTypeText.Read(row, 2)),
                start,
                CreateProperty(PropertyNames.Increment, row.GetString(7)),
                CreateProperty(PropertyNames.Minimum, row.GetString(8)),
                CreateProperty(PropertyNames.Maximum, row.GetString(9)),
                CreateProperty(PropertyNames.StartsAgain, GetText(row.GetBoolean(10))),
                cache);
        });
    }

    private Task<IList<ISpecificDatabaseObject>> ReadSynonymsAsync()
    {
        // The name of the database itself is removed: a copy of the database with another name has the same synonyms.
        var query = """
            SELECT SCHEMA_NAME(schema_id), name,
                CASE WHEN PARSENAME(base_object_name, 4) IS NULL AND DB_ID(PARSENAME(base_object_name, 3)) = DB_ID()
                    THEN COALESCE(QUOTENAME(PARSENAME(base_object_name, 2)), '') + '.' + QUOTENAME(PARSENAME(base_object_name, 1))
                    ELSE base_object_name END
            FROM sys.synonyms
            WHERE is_ms_shipped = 0
            ORDER BY SCHEMA_NAME(schema_id), name
            """;
        return ReadAsync(query, row => Create(SpecificDatabaseObjectTypeNames.Synonym, row.GetString(0), row.GetString(1), CreateSql(PropertyNames.Target, row.GetString(2))));
    }

    #endregion

    #region Types

    private Task<IList<ISpecificDatabaseObject>> ReadAliasTypesAsync()
    {
        // The base type is shown, not the name of the type itself.
        var query = """
            SELECT SCHEMA_NAME(schema_id), name, TYPE_NAME(system_type_id), CAST(max_length AS int), CAST(precision AS int), CAST(scale AS int), is_nullable
            FROM sys.types
            WHERE is_user_defined = 1 AND is_table_type = 0 AND is_assembly_type = 0
            ORDER BY SCHEMA_NAME(schema_id), name
            """;
        return ReadAsync(query, row => Create(SpecificDatabaseObjectTypeNames.Type, row.GetString(0), row.GetString(1),
            CreateProperty(PropertyNames.Kind, PropertyNames.AliasType),
            CreateProperty(PropertyNames.BaseType, ColumnTypeText.Read(row, 2)),
            CreateProperty(PropertyNames.AcceptsNull, GetText(row.GetBoolean(6)))));
    }

    private async Task<IList<ISpecificDatabaseObject>> ReadTableTypesAsync()
    {
        var types = new Dictionary<int, ISpecificDatabaseObject>();
        await ReadRowsAsync("SELECT type_table_object_id, SCHEMA_NAME(schema_id), name FROM sys.table_types WHERE is_user_defined = 1 ORDER BY SCHEMA_NAME(schema_id), name",
            row => types.Add(row.GetInt32(0), Create(SpecificDatabaseObjectTypeNames.Type, row.GetString(1), row.GetString(2), CreateProperty(PropertyNames.Kind, PropertyNames.TableType))));
        await ReadTableTypeColumnsAsync(types);
        await ReadTableTypeKeysAsync(types);
        await ReadTableTypeChecksAsync(types);
        return types.Values.ToList();
    }

    private Task ReadTableTypeColumnsAsync(IDictionary<int, ISpecificDatabaseObject> types)
    {
        var query = $"""
            SELECT c.object_id, c.name, {ColumnTypeText.GetColumns("c")}, c.is_nullable, c.is_identity, k.definition, d.definition
            FROM sys.columns c
            JOIN sys.table_types t ON t.type_table_object_id = c.object_id
            LEFT JOIN sys.computed_columns k ON k.object_id = c.object_id AND k.column_id = c.column_id
            LEFT JOIN sys.default_constraints d ON d.object_id = c.default_object_id
            ORDER BY c.object_id, c.column_id
            """;
        var positions = new Dictionary<int, int>();
        return ReadRowsAsync(query, row =>
        {
            var id = row.GetInt32(0);
            var position = positions[id] = positions.GetValueOrDefault(id) + 1;
            var details = new List<string> { ColumnTypeText.Read(row, 2), row.GetBoolean(6) ? "accepts NULL" : "required" };
            if (row.GetBoolean(7))
                details.Add("auto-increment");
            if (!row.IsDBNull(8))
                details.Add($"computed {ExpressionText.RemoveParentheses(row.GetString(8))}");
            if (!row.IsDBNull(9))
                details.Add($"default {ExpressionText.RemoveParentheses(row.GetString(9))}");
            details.Add($"position {position}");
            types[id].Properties.Add(CreateSql($"Column {row.GetString(1)}", string.Join(", ", details)));
        });
    }

    private async Task ReadTableTypeKeysAsync(IDictionary<int, ISpecificDatabaseObject> types)
    {
        var query = """
            SELECT i.object_id, i.index_id, i.is_primary_key, i.is_unique_constraint, i.is_unique, i.name, c.name, k.is_descending_key
            FROM sys.indexes i
            JOIN sys.table_types t ON t.type_table_object_id = i.object_id
            JOIN sys.index_columns k ON k.object_id = i.object_id AND k.index_id = i.index_id AND k.key_ordinal > 0
            JOIN sys.columns c ON c.object_id = k.object_id AND c.column_id = k.column_id
            ORDER BY i.object_id, i.index_id, k.key_ordinal
            """;
        var keys = new Dictionary<(int TypeId, int IndexId), (string Name, IList<string> Columns)>();
        await ReadRowsAsync(query, row =>
        {
            // SQL Server chooses the names of the keys and of the constraints of a table type, so they are not shown.
            var name = row.GetBoolean(2) ? "Primary key" : row.GetBoolean(3) ? "Unique constraint" : $"{(row.GetBoolean(4) ? "Unique index" : "Index")} {row.GetString(5)}";
            var id = (row.GetInt32(0), row.GetInt32(1));
            if (!keys.ContainsKey(id))
                keys.Add(id, (name, []));
            keys[id].Columns.Add(row.GetBoolean(7) ? $"{row.GetString(6)} descending" : row.GetString(6));
        });

        // SQL Server numbers the keys as it wants, so their content gives their order.
        var texts = keys.Select(item => (item.Key.TypeId, item.Value.Name, Text: string.Join(", ", item.Value.Columns)));
        foreach (var (typeId, name, text) in texts.OrderBy(item => item.Name, StringComparer.Ordinal).ThenBy(item => item.Text, StringComparer.Ordinal))
            AddOrComplete(types[typeId], name, text);
    }

    private Task ReadTableTypeChecksAsync(IDictionary<int, ISpecificDatabaseObject> types)
    {
        var query = """
            SELECT k.parent_object_id, k.definition
            FROM sys.check_constraints k
            JOIN sys.table_types t ON t.type_table_object_id = k.parent_object_id
            ORDER BY k.parent_object_id, k.definition
            """;
        return ReadRowsAsync(query, row => AddOrComplete(types[row.GetInt32(0)], "Check constraint", row.IsDBNull(1) ? null : ExpressionText.RemoveParentheses(row.GetString(1))));
    }

    #endregion

    #region Triggers and partitions

    private async Task<IList<ISpecificDatabaseObject>> ReadDatabaseTriggersAsync()
    {
        // A group, for example DDL_TABLE_EVENTS, is shown instead of each of its events.
        var query = """
            SELECT DISTINCT t.object_id, t.name, t.is_disabled, m.definition, COALESCE(e.event_group_type_desc, e.type_desc)
            FROM sys.triggers t
            LEFT JOIN sys.sql_modules m ON m.object_id = t.object_id
            LEFT JOIN sys.trigger_events e ON e.object_id = t.object_id
            WHERE t.parent_class = 0 AND t.is_ms_shipped = 0
            ORDER BY t.name, 5
            """;
        var triggers = new Dictionary<int, ISpecificDatabaseObject>();
        await ReadRowsAsync(query, row =>
        {
            if (!triggers.TryGetValue(row.GetInt32(0), out var trigger))
            {
                trigger = Create(SpecificDatabaseObjectTypeNames.DatabaseTrigger, null, row.GetString(1), CreateProperty(PropertyNames.Enabled, GetText(!row.GetBoolean(2))));
                trigger.Definition = row.IsDBNull(3) ? null : row.GetString(3);
                trigger.IsDefinitionReadable = trigger.Definition is not null;
                triggers.Add(row.GetInt32(0), trigger);
            }
            AddOrComplete(trigger, "Events", row.IsDBNull(4) ? null : row.GetString(4));
        });
        return triggers.Values.ToList();
    }

    private async Task<IList<ISpecificDatabaseObject>> ReadPartitionFunctionsAsync()
    {
        var query = $"""
            SELECT f.function_id, f.name, f.boundary_value_on_right, {ColumnTypeText.GetColumns("p")}, v.boundary_id, v.value
            FROM sys.partition_functions f
            JOIN sys.partition_parameters p ON p.function_id = f.function_id AND p.parameter_id = 1
            LEFT JOIN sys.partition_range_values v ON v.function_id = f.function_id AND v.parameter_id = 1
            WHERE f.is_system = 0
            ORDER BY f.name, v.boundary_id
            """;
        var functions = new Dictionary<int, ISpecificDatabaseObject>();
        await ReadRowsAsync(query, row =>
        {
            if (!functions.TryGetValue(row.GetInt32(0), out var function))
            {
                function = Create(SpecificDatabaseObjectTypeNames.PartitionFunction, null, row.GetString(1),
                    CreateProperty(PropertyNames.DataType, ColumnTypeText.Read(row, 3)),
                    CreateProperty("A limit belongs to", row.GetBoolean(2) ? "The next partition (RIGHT)" : "The previous partition (LEFT)"));
                functions.Add(row.GetInt32(0), function);
            }
            if (!row.IsDBNull(7))
                AddOrComplete(function, "Limits", GetLimit(row.GetValue(8)));
        });
        return functions.Values.ToList();
    }

    // The same text on every computer, whatever its language.
    private static string GetLimit(object value) => value switch
    {
        DBNull => "NULL",
        byte[] bytes => $"0x{Convert.ToHexString(bytes)}",
        DateTime { TimeOfDay.Ticks: 0 } date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTime date => date.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture),
        DateTimeOffset date => date.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF zzz", CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""
    };

    private async Task<IList<ISpecificDatabaseObject>> ReadPartitionSchemesAsync()
    {
        // A scheme can have one more filegroup, ready for the next partition. It is not used yet.
        var query = """
            SELECT s.data_space_id, s.name, f.name, g.name
            FROM sys.partition_schemes s
            JOIN sys.partition_functions f ON f.function_id = s.function_id
            JOIN sys.destination_data_spaces d ON d.partition_scheme_id = s.data_space_id AND d.destination_id <= f.fanout
            JOIN sys.data_spaces g ON g.data_space_id = d.data_space_id
            WHERE s.is_system = 0
            ORDER BY s.name, d.destination_id
            """;
        var schemes = new Dictionary<int, ISpecificDatabaseObject>();
        await ReadRowsAsync(query, row =>
        {
            if (!schemes.TryGetValue(row.GetInt32(0), out var scheme))
            {
                scheme = Create(SpecificDatabaseObjectTypeNames.PartitionScheme, null, row.GetString(1), CreateProperty("Partition function", row.GetString(2)));
                schemes.Add(row.GetInt32(0), scheme);
            }
            AddOrComplete(scheme, "Filegroups", row.GetString(3));
        });
        return schemes.Values.ToList();
    }

    #endregion

    private async Task<IList<ISpecificDatabaseObject>> ReadAsync(string query, Func<SqlDataReader, ISpecificDatabaseObject> create)
    {
        var objects = new List<ISpecificDatabaseObject>();
        await ReadRowsAsync(query, row => objects.Add(create(row)));
        return objects;
    }

    private async Task ReadRowsAsync(string query, Action<SqlDataReader> readRow)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = query;
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            readRow(reader);
    }
}
