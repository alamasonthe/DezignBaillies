using System.Data;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Structure;
using Microsoft.Data.SqlClient;

namespace SqlServer;

/// <summary>Reads the structure in the catalog of the database, with one query for each kind of object.</summary>
internal class StructureReader(SqlConnection connection, IEntityFactory factory, ILogger logger)
{
    private IDictionary<int, ITable> Tables { get; set; } = new Dictionary<int, ITable>();
    private IDictionary<int, IView> Views { get; set; } = new Dictionary<int, IView>();
    private IDictionary<int, IStoredProcedure> StoredProcedures { get; set; } = new Dictionary<int, IStoredProcedure>();
    private IDictionary<int, IFunction> Functions { get; set; } = new Dictionary<int, IFunction>();
    private int UnreadableDefinitionCount { get; set; }
    private bool CanReadDefinitions { get; set; }
    private bool CanSeeEverything { get; set; }
    private IDictionary<StructureKindEnum, int> UnreadableTextCounts { get; set; } = new Dictionary<StructureKindEnum, int>();

    private static string HiddenReason { get; set; } = "The login does not have the VIEW DEFINITION permission on the database, so SQL Server may hide some of them.";
    private static int PermissionDeniedError { get; set; } = 229;
    private static int UsedColumnsGroupSize { get; set; } = 100;

    // The tools of SQL Server mark their own objects, for example "sysdiagrams", with an extended property.
    private static string UserObjectCondition { get; set; } = """
        o.is_ms_shipped = 0 AND NOT EXISTS
            (SELECT 1 FROM sys.extended_properties p
             WHERE p.class = 1 AND p.major_id = o.object_id AND p.minor_id = 0
               AND p.name = 'microsoft_database_tools_support')
        """;

    private IDictionary<(int TableId, int ColumnId), IColumn> Columns { get; set; } = new Dictionary<(int, int), IColumn>();
    private static int ClusteredColumnstoreType { get; set; } = 5;

    private IDictionary<(int ViewId, int ColumnId), IColumn> ViewColumns { get; set; } = new Dictionary<(int, int), IColumn>();

    internal async Task<IDatabaseStructure> ReadAsync()
    {
        await CheckPermissionAsync();
        await ReadTablesAsync();
        await ReadViewsAsync();
        await ReadColumnsAsync();
        await ReadHistoryTablesAsync();
        await ReadPrimaryKeysAsync();
        await ReadForeignKeysAsync();
        await ReadIndexesAsync();
        await ReadUniqueConstraintsAsync();
        await ReadCheckConstraintsAsync();
        await ReadTriggersAsync();
        await ReadStoredProceduresAsync();
        await ReadFunctionsAsync();
        await ReadDependenciesAsync();
        await ReadParametersAsync();
        ReportUnreadableDefinitions();

        var structure = factory.CreateDatabaseStructure(CreateSchemas());
        foreach (var kind in Enum.GetValues<StructureKindEnum>())
            structure.Readings.Add(kind, CreateReading(kind));

        // The kinds are always the same. Each of them tells how its objects were read.
        structure.Readings[StructureKindEnum.SpecificObjects] = factory.CreateStructureReading(ReadingStateEnum.Complete, null);
        structure.SpecificKinds = await new SpecificObjectReader(connection, factory, CanSeeEverything ? null : HiddenReason).ReadAsync();
        return structure;
    }

    private IStructureReading CreateReading(StructureKindEnum kind)
    {
        var reasons = new List<string>();
        if (!CanSeeEverything)
            reasons.Add(HiddenReason);
        if (UnreadableTextCounts.TryGetValue(kind, out var count))
            reasons.Add($"SQL Server does not give the text of some of them ({count}).");
        return factory.CreateStructureReading(reasons.Count == 0 ? ReadingStateEnum.Complete : ReadingStateEnum.Partial,
            reasons.Count == 0 ? null : string.Join(" ", reasons));
    }

    private void CountUnreadableText(StructureKindEnum kind) =>
        UnreadableTextCounts[kind] = UnreadableTextCounts.TryGetValue(kind, out var count) ? count + 1 : 1;

    private IList<ISchema> CreateSchemas()
    {
        var tables = Tables.Values.ToLookup(table => table.SchemaName);
        var views = Views.Values.ToLookup(view => view.SchemaName);
        var storedProcedures = StoredProcedures.Values.ToLookup(procedure => procedure.SchemaName);
        var functions = Functions.Values.ToLookup(function => function.SchemaName);

        return tables.Select(schema => schema.Key)
            .Union(views.Select(schema => schema.Key))
            .Union(storedProcedures.Select(schema => schema.Key))
            .Union(functions.Select(schema => schema.Key))
            .Select(name => factory.CreateSchema(null, name,
                tables[name].ToList(), views[name].ToList(), storedProcedures[name].ToList(), functions[name].ToList()))
            .ToList();
    }

    // SQL Server hides the objects that the login is not allowed to see, without any error.
    private Task CheckPermissionAsync()
    {
        return ReadAsync("SELECT HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'VIEW DEFINITION')", row =>
        {
            CanReadDefinitions = !row.IsDBNull(0) && row.GetInt32(0) == 1;
            CanSeeEverything = CanReadDefinitions;
            if (!CanReadDefinitions)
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

    // The history of a table is in another table. SQL Server chooses the name of this one when the user gives none.
    private async Task ReadHistoryTablesAsync()
    {
        // Before SQL Server 2016, there is no history. Azure SQL has one, whatever its version number.
        var hasHistory = false;
        await ReadAsync("SELECT COUNT(*) FROM sys.all_columns WHERE object_id = OBJECT_ID('sys.tables') AND name = 'temporal_type'", row => hasHistory = row.GetInt32(0) > 0);
        if (!hasHistory)
            return;

        var query = """
            SELECT p.object_id, f.name, l.name
            FROM sys.periods p
            JOIN sys.columns f ON f.object_id = p.object_id AND f.column_id = p.start_column_id
            JOIN sys.columns l ON l.object_id = p.object_id AND l.column_id = p.end_column_id
            """;
        await ReadAsync(query, row =>
        {
            if (Tables.TryGetValue(row.GetInt32(0), out var table))
                Add(table, PropertyNames.PeriodColumns, $"{row.GetString(1)}, {row.GetString(2)}");
        });

        query = """
            SELECT t.object_id, h.object_id, CAST(CASE WHEN h.name LIKE CONCAT('MSSQL[_]TemporalHistoryFor[_]', t.object_id, '%') THEN 1 ELSE 0 END AS bit)
            FROM sys.tables t JOIN sys.tables h ON h.object_id = t.history_table_id
            """;
        await ReadAsync(query, row =>
        {
            if (!Tables.TryGetValue(row.GetInt32(0), out var table))
                return;

            // The history table may be hidden to the login.
            var isGenerated = row.GetBoolean(2);
            Tables.TryGetValue(row.GetInt32(1), out var history);
            if (isGenerated)
                history?.CreatedFor = $"{table.SchemaName}.{table.Name}";
            Add(table, PropertyNames.HistoryTable, isGenerated ? PropertyNames.GeneratedName : history is null ? null : $"{history.SchemaName}.{history.Name}");
        });
    }

    private Task ReadViewsAsync()
    {
        return ReadModulesAsync(StructureKindEnum.Views, "sys.views", (id, schema, name, definition, _) =>
            Views.Add(id, factory.CreateView(schema, name, [], definition)));
    }

    private async Task ReadDependenciesAsync()
    {
        var objects = new Dictionary<int, IDependentObject>();
        foreach (var (id, view) in Views)
            objects.Add(id, view);
        foreach (var (id, procedure) in StoredProcedures)
            objects.Add(id, procedure);
        foreach (var (id, function) in Functions)
            objects.Add(id, function);
        if (objects.Count == 0)
            return;

        // A method of a column, for example "Place.ToString()", looks like a function that does not exist.
        // A view with SCHEMABINDING has one row for each column. A synonym is replaced by its object, when it is in this database.
        // When a procedure is called without its schema, SQL Server looks in the default schema of the user, then in "dbo".
        // Only the second one is the same for everyone.
        var query = """
            SELECT DISTINCT d.referencing_id, t.object_id, CAST(CASE WHEN y.object_id IS NULL THEN 0 ELSE 1 END AS bit)
            FROM sys.sql_expression_dependencies d
            JOIN sys.objects u ON u.object_id = d.referencing_id AND u.type IN ('V', 'P', 'FN', 'IF', 'TF')
            CROSS APPLY (SELECT CASE
                WHEN d.referenced_id IS NULL AND d.referenced_server_name IS NULL AND (DB_ID(d.referenced_database_name) = DB_ID()
                    OR (d.referenced_database_name IS NULL AND d.is_caller_dependent = 1))
                THEN OBJECT_ID(QUOTENAME(COALESCE(d.referenced_schema_name, 'dbo')) + '.' + QUOTENAME(d.referenced_entity_name))
                ELSE d.referenced_id END AS object_id) r
            LEFT JOIN sys.synonyms y ON y.object_id = r.object_id
            CROSS APPLY (SELECT CASE
                WHEN y.object_id IS NOT NULL THEN CASE
                    WHEN PARSENAME(y.base_object_name, 4) IS NULL
                        AND (PARSENAME(y.base_object_name, 3) IS NULL OR DB_ID(PARSENAME(y.base_object_name, 3)) = DB_ID())
                    THEN OBJECT_ID(y.base_object_name) END
                ELSE r.object_id END AS object_id) t
            WHERE d.referencing_class = 1 AND d.referenced_class = 1
                AND (d.is_ambiguous = 0 OR d.referenced_id IS NOT NULL)
            ORDER BY d.referencing_id, t.object_id
            """;
        var links = new List<(int SourceId, int? ObjectId, bool IsSynonym)>();
        try
        {
            if (CanReadDefinitions)
                await ReadAsync(query, row => links.Add((row.GetInt32(0), row.IsDBNull(1) ? null : row.GetInt32(1), row.GetBoolean(2))));
        }
        catch (SqlException error) when (error.Number == PermissionDeniedError)
        {
            CanReadDefinitions = false;
        }

        if (!CanReadDefinitions)
        {
            var reason = "The login needs the VIEW DEFINITION permission on the database and the SELECT permission on sys.sql_expression_dependencies.";
            logger.Log(LogLevelEnum.Warning, $"The tables used by the views, the stored procedures and the functions cannot be read. {reason}");
            foreach (var item in objects.Values)
                item.DependenciesError ??= reason;
            return;
        }

        foreach (var item in objects.Values.Where(item => item.DependenciesError is null))
            item.Dependencies = factory.CreateDependencies([], [], [], []);

        var ignoredCount = 0;
        foreach (var (sourceId, objectId) in links.Select(link => (link.SourceId, link.ObjectId)).Distinct())
        {
            if (objects.TryGetValue(sourceId, out var source) && source.Dependencies is { } dependencies
                && !AddDependency(dependencies, objectId ?? 0))
                ignoredCount++;
        }

        if (ignoredCount > 0)
            logger.Log(LogLevelEnum.Warning,
                $"Some objects used by the views, the stored procedures and the functions are ignored ({ignoredCount}). They are missing, in another database, or written in .NET.");

        // SQL Server does not tell which columns are used through a synonym.
        await ReadUsedColumnsAsync(objects, links.Where(link => link.IsSynonym).Select(link => (link.SourceId, link.ObjectId ?? 0)).ToHashSet());
    }

    // One query for each object would be slow, but an object that cannot be compiled stops a whole query.
    // The objects of a group that fails are therefore read one by one.
    private async Task ReadUsedColumnsAsync(IDictionary<int, IDependentObject> objects, ISet<(int SourceId, int TableId)> hiddenLinks)
    {
        var sources = objects.Where(item => item.Value.Dependencies?.Tables.Count > 0).ToDictionary();
        foreach (var item in sources.Values)
        {
            foreach (var table in item.Dependencies!.Tables)
                item.Dependencies.UsedColumns.Add(table, null);
        }

        var groups = new Queue<int[]>(sources.Keys.Chunk(UsedColumnsGroupSize));
        var failureCount = 0;
        while (groups.TryDequeue(out var group))
        {
            try
            {
                await ReadUsedColumnsAsync(group, sources, hiddenLinks);
            }
            catch (SqlException error) when (error.Number == PermissionDeniedError)
            {
                logger.Log(LogLevelEnum.Warning, "The columns used by the views, the stored procedures and the functions cannot be read. The login needs the SELECT permission on sys.dm_sql_referenced_entities.");
                return;
            }
            catch (SqlException) when (connection.State == ConnectionState.Open)
            {
                if (group.Length == 1)
                    failureCount++;
                foreach (var id in group.Length == 1 ? [] : group)
                    groups.Enqueue([id]);
            }
        }

        if (failureCount > 0)
            logger.Log(LogLevelEnum.Warning,
                $"The columns used by some views, stored procedures or functions cannot be read ({failureCount}). They use something that does not exist.");
    }

    private async Task ReadUsedColumnsAsync(IList<int> group, IDictionary<int, IDependentObject> sources, ISet<(int SourceId, int TableId)> hiddenLinks)
    {
        // The columns of a statement that uses a temporary table are not found, and the ones of an INSERT without list are not given.
        // The ids of another database could be the ones of other tables here.
        var query = $"""
            SELECT o.object_id, r.referenced_id, r.referenced_minor_id,
                CAST(CASE WHEN r.is_all_columns_found = 1 AND r.is_incomplete = 0 AND r.is_insert_all = 0 THEN 1 ELSE 0 END AS bit)
            FROM sys.objects o JOIN sys.schemas s ON s.schema_id = o.schema_id
            CROSS APPLY sys.dm_sql_referenced_entities(QUOTENAME(s.name) + '.' + QUOTENAME(o.name), 'OBJECT') r
            WHERE o.object_id IN ({string.Join(", ", group)}) AND r.referenced_class = 1 AND r.referenced_id IS NOT NULL
                AND r.referenced_server_name IS NULL AND (r.referenced_database_name IS NULL OR DB_ID(r.referenced_database_name) = DB_ID())
            ORDER BY o.object_id, r.referenced_id, r.referenced_minor_id
            """;
        var rows = new List<(int SourceId, int TableId, int ColumnId, bool IsComplete)>();
        await ReadAsync(query, row => rows.Add((row.GetInt32(0), row.GetInt32(1), row.GetInt32(2), row.GetBoolean(3))));

        // The rows of an object that fails are incomplete, so they are used only when the whole query succeeds.
        foreach (var link in rows.GroupBy(row => (row.SourceId, row.TableId)))
        {
            if (!Tables.TryGetValue(link.Key.TableId, out var table) || hiddenLinks.Contains(link.Key) || link.Any(row => !row.IsComplete))
                continue;

            var usedColumns = sources[link.Key.SourceId].Dependencies!.UsedColumns;
            if (usedColumns.ContainsKey(table))
                usedColumns[table] = link.Where(row => row.ColumnId > 0).Select(row => Columns[(row.TableId, row.ColumnId)]).Distinct().ToList();
        }
    }

    private bool AddDependency(IDependencies dependencies, int objectId)
    {
        if (Tables.TryGetValue(objectId, out var table))
            dependencies.Tables.Add(table);
        else if (Views.TryGetValue(objectId, out var view))
            dependencies.Views.Add(view);
        else if (StoredProcedures.TryGetValue(objectId, out var procedure) && procedure.Dependencies is not null)
            dependencies.StoredProcedures.Add(procedure);
        else if (Functions.TryGetValue(objectId, out var function) && function.Dependencies is not null)
            dependencies.Functions.Add(function);
        else
            return false;

        return true;
    }

    // Only the number 1 of the numbered procedures, a deprecated feature, is in this catalog view.
    private Task ReadStoredProceduresAsync()
    {
        return ReadModulesAsync(StructureKindEnum.StoredProcedures, "sys.procedures", (id, schema, name, definition, hasSqlText) =>
        {
            var procedure = factory.CreateStoredProcedure(schema, name, [], definition);
            procedure.DependenciesError = hasSqlText ? null : "The procedure is written in .NET, so SQL Server does not know what it uses.";
            StoredProcedures.Add(id, procedure);
        });
    }

    // SQL Server has no catalog view for the functions alone. "FS", "FT" and "AF" are written in .NET.
    private Task ReadFunctionsAsync()
    {
        var source = "(SELECT * FROM sys.objects WHERE type IN ('FN', 'IF', 'TF', 'FS', 'FT', 'AF'))";
        return ReadModulesAsync(StructureKindEnum.Functions, source, (id, schema, name, definition, hasSqlText) =>
        {
            var function = factory.CreateFunction(schema, name, definition);
            function.DependenciesError = hasSqlText ? null : "The function is written in .NET, so SQL Server does not know what it uses.";
            Functions.Add(id, function);
        });
    }

    private Task ReadModulesAsync(StructureKindEnum kind, string source, Action<int, string, string, string?, bool> add)
    {
        // A procedure or a function written in .NET has no row in sys.sql_modules, because it has no SQL text.
        var query = $"""
            SELECT o.object_id, s.name, o.name, m.definition, m.object_id
            FROM {source} o JOIN sys.schemas s ON s.schema_id = o.schema_id
            LEFT JOIN sys.sql_modules m ON m.object_id = o.object_id
            WHERE {UserObjectCondition}
            ORDER BY s.name, o.name
            """;
        return ReadAsync(query, row =>
        {
            var definition = row.IsDBNull(3) ? null : row.GetString(3);
            if (definition is null)
                CountUnreadableText(kind);
            if (definition is null && !row.IsDBNull(4))
                UnreadableDefinitionCount++;

            add(row.GetInt32(0), row.GetString(1), row.GetString(2), definition, !row.IsDBNull(4));
        });
    }

    private void ReportUnreadableDefinitions()
    {
        if (UnreadableDefinitionCount > 0)
            logger.Log(LogLevelEnum.Warning,
                $"The SQL text of some views, stored procedures or functions cannot be read ({UnreadableDefinitionCount}). It is encrypted, or the login does not have the VIEW DEFINITION permission.");
    }

    private Task ReadParametersAsync()
    {
        // SQL Server does not distinguish an output parameter from an input and output one.
        var query = $"""
            SELECT a.object_id, a.name, a.is_output, a.is_cursor_ref, {ColumnTypeText.GetColumns("a")}
            FROM sys.parameters a JOIN sys.procedures o ON o.object_id = a.object_id
            ORDER BY a.object_id, a.parameter_id
            """;
        return ReadAsync(query, row =>
        {
            if (!StoredProcedures.TryGetValue(row.GetInt32(0), out var procedure))
                return;

            var type = row.GetBoolean(3) ? "cursor" : ColumnTypeText.Read(row, 4);
            var direction = row.GetBoolean(2) ? ParameterDirectionEnum.InputOutput : ParameterDirectionEnum.Input;
            procedure.Parameters.Add(factory.CreateProcedureParameter(row.GetString(1), type, direction));
        });
    }

    private Task ReadColumnsAsync()
    {
        // A default is a constraint, or an independent object bound to the column, which is a deprecated feature with its own SQL text.
        var query = $"""
            SELECT c.object_id, c.column_id, c.name, c.is_nullable, {ColumnTypeText.GetColumns("c")},
                c.is_identity, c.is_computed, k.definition, c.default_object_id, COALESCE(d.definition, m.definition),
                CONVERT(nvarchar(50), n.seed_value), CONVERT(nvarchar(50), n.increment_value), k.is_persisted,
                c.collation_name, CONVERT(nvarchar(128), DATABASEPROPERTYEX(DB_NAME(), 'Collation'))
            FROM sys.columns c JOIN sys.objects o ON o.object_id = c.object_id
            LEFT JOIN sys.computed_columns k ON k.object_id = c.object_id AND k.column_id = c.column_id
            LEFT JOIN sys.identity_columns n ON n.object_id = c.object_id AND n.column_id = c.column_id
            LEFT JOIN sys.default_constraints d ON d.object_id = c.default_object_id
            LEFT JOIN sys.sql_modules m ON m.object_id = c.default_object_id
            WHERE o.type IN ('U', 'V')
            ORDER BY c.object_id, c.column_id
            """;
        return ReadAsync(query, row =>
        {
            var id = row.GetInt32(0);
            var column = factory.CreateColumn(row.GetString(2), ColumnTypeText.Read(row, 4), row.GetBoolean(3));
            if (Views.TryGetValue(id, out var view))
            {
                view.Columns.Add(column);
                ViewColumns.Add((id, row.GetInt32(1)), column);
            }
            else if (Tables.TryGetValue(id, out var table))
            {
                table.Columns.Add(column);
                Columns.Add((id, row.GetInt32(1)), column);
                column.IsAutoIncrement = row.GetBoolean(8);
                column.IsComputed = row.GetBoolean(9);
                column.ComputedExpression = ExpressionText.RemoveParentheses(GetText(row, 10));
                column.DefaultExpression = ExpressionText.RemoveParentheses(GetText(row, 12));
                AddColumnProperties(column, row);
                if (column.IsComputed && column.ComputedExpression is null)
                    CountUnreadableText(StructureKindEnum.ComputedColumns);
                if (row.GetInt32(11) != 0 && column.DefaultExpression is null)
                    CountUnreadableText(StructureKindEnum.ColumnDefaults);
            }
        });
    }

    private void AddColumnProperties(IColumn column, SqlDataReader row)
    {
        // The last number given changes each time the table is used, so it is not read.
        if (GetText(row, 13) is { } start)
            Add(column, PropertyNames.AutoIncrementStart, start);
        if (GetText(row, 14) is { } step)
            Add(column, PropertyNames.AutoIncrementStep, step);
        if (!row.IsDBNull(15))
            Add(column, PropertyNames.IsStored, GetText(row.GetBoolean(15)));

        // Two databases can have different collations. Only a column that does not follow its database has its own.
        if (GetText(row, 16) is { } collation && collation != GetText(row, 17))
            Add(column, PropertyNames.Collation, collation);
    }

    private void Add(ISpecificDetails owner, string name, string? value) => owner.SpecificProperties.Add(factory.CreateSpecificProperty(name, value));

    private static string GetText(bool value) => value ? "Yes" : "No";

    // For example "NONCLUSTERED COLUMNSTORE" in the catalog.
    private static string GetIndexKind(string type) => type == "XML" ? type : $"{type[..1]}{type[1..].ToLowerInvariant()}";

    private async Task ReadPrimaryKeysAsync()
    {
        var query = """
            SELECT k.parent_object_id, k.name, c.column_id, k.is_system_named, i.type_desc
            FROM sys.key_constraints k
            JOIN sys.index_columns c ON c.object_id = k.parent_object_id AND c.index_id = k.unique_index_id
            JOIN sys.indexes i ON i.object_id = k.parent_object_id AND i.index_id = k.unique_index_id
            WHERE k.type = 'PK' AND c.key_ordinal > 0
            ORDER BY k.parent_object_id, c.key_ordinal
            """;
        await ReadAsync(query, row =>
        {
            if (!Columns.TryGetValue((row.GetInt32(0), row.GetInt32(2)), out var column))
                return;

            var table = Tables[row.GetInt32(0)];
            if (table.PrimaryKey is null)
            {
                table.PrimaryKey = factory.CreatePrimaryKey(row.GetString(1), []);
                table.PrimaryKey.IsNameGenerated = row.GetBoolean(3);
                Add(table.PrimaryKey, PropertyNames.IndexKind, GetIndexKind(row.GetString(4)));
            }
            table.PrimaryKey.Columns.Add(column);
        });
    }

    private async Task ReadForeignKeysAsync()
    {
        var query = """
            SELECT f.object_id, f.name, f.parent_object_id, c.parent_column_id, f.referenced_object_id, c.referenced_column_id,
                f.is_system_named, CAST(f.delete_referential_action AS int), CAST(f.update_referential_action AS int),
                f.is_disabled, f.is_not_trusted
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
                foreignKey.IsNameGenerated = row.GetBoolean(6);
                foreignKey.DeleteAction = GetAction(row.GetInt32(7));
                foreignKey.UpdateAction = GetAction(row.GetInt32(8));
                AddState(foreignKey, row, 9);
                foreignKeys.Add(row.GetInt32(0), foreignKey);
                Tables[row.GetInt32(2)].ForeignKeys.Add(foreignKey);
            }
            foreignKey.ColumnPairs.Add((source, referenced));
        });
    }

    // SQL Server does not trust a constraint when some rows were added without checking it.
    private void AddState(ISpecificDetails constraint, SqlDataReader row, int index)
    {
        Add(constraint, PropertyNames.Enabled, GetText(!row.GetBoolean(index)));
        Add(constraint, PropertyNames.AllRowsChecked, GetText(!row.GetBoolean(index + 1)));
    }

    private static ReferentialActionEnum GetAction(int action) => action switch
    {
        1 => ReferentialActionEnum.Cascade,
        2 => ReferentialActionEnum.SetNull,
        3 => ReferentialActionEnum.SetDefault,
        _ => ReferentialActionEnum.NoAction
    };

    private async Task ReadIndexesAsync()
    {
        // The indexes of the keys and of the unique constraints are described with them. A hypothetical index is a leftover of a tuning tool.
        // The included columns are not keys. A columnstore index only has columns of this sort.
        var query = """
            SELECT i.object_id, i.index_id, i.name, i.is_unique, i.has_filter, i.filter_definition, c.column_id, c.is_descending_key,
                i.type_desc, i.is_disabled
            FROM sys.indexes i
            LEFT JOIN sys.index_columns c ON c.object_id = i.object_id AND c.index_id = i.index_id AND c.key_ordinal > 0
            WHERE i.type > 0 AND i.is_primary_key = 0 AND i.is_unique_constraint = 0 AND i.is_hypothetical = 0
            ORDER BY i.object_id, i.name, i.index_id, c.key_ordinal
            """;
        var indexes = new Dictionary<(int, int), IIndex>();
        await ReadAsync(query, row =>
        {
            var (ownerId, indexId) = (row.GetInt32(0), row.GetInt32(1));
            var owner = Tables.TryGetValue(ownerId, out var table) ? table.Indexes : Views.TryGetValue(ownerId, out var view) ? view.Indexes : null;
            if (owner is null)
                return;

            if (!indexes.TryGetValue((ownerId, indexId), out var index))
            {
                index = factory.CreateIndex(row.GetString(2), row.GetBoolean(3), []);
                index.IsFiltered = row.GetBoolean(4);
                index.FilterExpression = ExpressionText.RemoveParentheses(GetText(row, 5));
                if (index.IsFiltered && index.FilterExpression is null)
                    CountUnreadableText(StructureKindEnum.Indexes);
                Add(index, PropertyNames.IndexKind, GetIndexKind(row.GetString(8)));
                Add(index, PropertyNames.Enabled, GetText(!row.GetBoolean(9)));
                indexes.Add((ownerId, indexId), index);
                owner.Add(index);
            }

            if (row.IsDBNull(6))
                return;

            var columnId = (ownerId, row.GetInt32(6));
            if (Columns.TryGetValue(columnId, out var column) || ViewColumns.TryGetValue(columnId, out column))
                index.Columns.Add(factory.CreateIndexColumn(column, null, row.GetBoolean(7)));
        });
        await ReadIncludedColumnsAsync(indexes);
    }

    // Their order has no effect, so they are always in the same one. A clustered columnstore index contains the whole table.
    private async Task ReadIncludedColumnsAsync(IDictionary<(int, int), IIndex> indexes)
    {
        var query = $"""
            SELECT c.object_id, c.index_id, n.name
            FROM sys.index_columns c
            JOIN sys.indexes i ON i.object_id = c.object_id AND i.index_id = c.index_id
            JOIN sys.columns n ON n.object_id = c.object_id AND n.column_id = c.column_id
            WHERE c.is_included_column = 1 AND i.type <> {ClusteredColumnstoreType}
            """;
        var names = new List<((int, int) Index, string Name)>();
        await ReadAsync(query, row => names.Add(((row.GetInt32(0), row.GetInt32(1)), row.GetString(2))));
        foreach (var group in names.GroupBy(item => item.Index, item => item.Name))
        {
            if (indexes.TryGetValue(group.Key, out var index))
                Add(index, PropertyNames.IncludedColumns, string.Join(", ", group.Order(StringComparer.OrdinalIgnoreCase)));
        }
    }

    private Task ReadUniqueConstraintsAsync()
    {
        var query = """
            SELECT k.parent_object_id, k.object_id, k.name, k.is_system_named, c.column_id, i.type_desc
            FROM sys.key_constraints k
            JOIN sys.index_columns c ON c.object_id = k.parent_object_id AND c.index_id = k.unique_index_id
            JOIN sys.indexes i ON i.object_id = k.parent_object_id AND i.index_id = k.unique_index_id
            WHERE k.type = 'UQ' AND c.key_ordinal > 0
            ORDER BY k.parent_object_id, k.name, k.object_id, c.key_ordinal
            """;
        var constraints = new Dictionary<int, IUniqueConstraint>();
        return ReadAsync(query, row =>
        {
            if (!Columns.TryGetValue((row.GetInt32(0), row.GetInt32(4)), out var column))
                return;

            if (!constraints.TryGetValue(row.GetInt32(1), out var constraint))
            {
                constraint = factory.CreateUniqueConstraint(row.GetString(2), []);
                constraint.IsNameGenerated = row.GetBoolean(3);
                Add(constraint, PropertyNames.IndexKind, GetIndexKind(row.GetString(5)));
                constraints.Add(row.GetInt32(1), constraint);
                Tables[row.GetInt32(0)].UniqueConstraints.Add(constraint);
            }
            constraint.Columns.Add(column);
        });
    }

    private Task ReadCheckConstraintsAsync()
    {
        var query = """
            SELECT k.parent_object_id, k.name, k.is_system_named, k.definition, k.is_disabled, k.is_not_trusted
            FROM sys.check_constraints k
            ORDER BY k.parent_object_id, k.name, k.object_id
            """;
        return ReadAsync(query, row =>
        {
            if (!Tables.TryGetValue(row.GetInt32(0), out var table))
                return;

            var constraint = factory.CreateCheckConstraint(row.GetString(1), ExpressionText.RemoveParentheses(GetText(row, 3)));
            constraint.IsNameGenerated = row.GetBoolean(2);
            AddState(constraint, row, 4);
            if (constraint.Expression is null)
                CountUnreadableText(StructureKindEnum.CheckConstraints);
            table.CheckConstraints.Add(constraint);
        });
    }

    // The triggers of the database itself have no table, so they are not here.
    private Task ReadTriggersAsync()
    {
        var query = """
            SELECT t.parent_id, t.object_id, t.name, t.is_instead_of_trigger, t.is_disabled, m.definition, e.type_desc
            FROM sys.triggers t
            LEFT JOIN sys.sql_modules m ON m.object_id = t.object_id
            LEFT JOIN sys.trigger_events e ON e.object_id = t.object_id
            WHERE t.parent_class = 1 AND t.is_ms_shipped = 0
            ORDER BY t.parent_id, t.name, t.object_id, e.type
            """;
        var triggers = new Dictionary<int, ITrigger>();
        return ReadAsync(query, row =>
        {
            var ownerId = row.GetInt32(0);
            var owner = Tables.TryGetValue(ownerId, out var table) ? table.Triggers : Views.TryGetValue(ownerId, out var view) ? view.Triggers : null;
            if (owner is null)
                return;

            if (!triggers.TryGetValue(row.GetInt32(1), out var trigger))
            {
                var timing = row.GetBoolean(3) ? TriggerTimingEnum.InsteadOf : TriggerTimingEnum.After;
                trigger = factory.CreateTrigger(row.GetString(2), timing, [], GetText(row, 5));
                trigger.IsEnabled = !row.GetBoolean(4);
                if (trigger.Definition is null)
                    CountUnreadableText(StructureKindEnum.Triggers);
                triggers.Add(row.GetInt32(1), trigger);
                owner.Add(trigger);
            }

            if (GetText(row, 6) is { } name && Enum.TryParse<TriggerEventEnum>(name, true, out var triggerEvent))
                trigger.Events.Add(triggerEvent);
        });
    }

    private static string? GetText(SqlDataReader row, int index) => row.IsDBNull(index) ? null : row.GetString(index);

    private async Task ReadAsync(string query, Action<SqlDataReader> readRow)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = query;
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            readRow(reader);
    }
}
