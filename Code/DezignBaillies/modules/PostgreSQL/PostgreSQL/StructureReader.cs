using System.Data;
using System.Globalization;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Structure;
using Npgsql;

namespace PostgreSQL;

/// <summary>Reads the structure in the system catalogs of the database, with one query for each kind of object.</summary>
internal class StructureReader(NpgsqlConnection connection, IEntityFactory factory, ILogger logger)
{
    private IDictionary<uint, ITable> Tables { get; set; } = new Dictionary<uint, ITable>();
    private IDictionary<uint, IView> Views { get; set; } = new Dictionary<uint, IView>();
    private IDictionary<uint, IStoredProcedure> StoredProcedures { get; set; } = new Dictionary<uint, IStoredProcedure>();
    private IDictionary<uint, IFunction> Functions { get; set; } = new Dictionary<uint, IFunction>();
    private IDictionary<(uint TableId, short ColumnId), IColumn> Columns { get; set; } = new Dictionary<(uint, short), IColumn>();
    private IDictionary<(uint ViewId, short ColumnId), IColumn> ViewColumns { get; set; } = new Dictionary<(uint, short), IColumn>();

    // The schemas "pg_..." belong to PostgreSQL, which also uses them for the temporary objects.
    private static string UserSchemaCondition { get; set; } = "n.nspname !~ '^pg_' AND n.nspname <> 'information_schema'";

    private static string GetExtensionCondition(string catalog) => $"""
        NOT EXISTS (SELECT 1 FROM pg_depend e WHERE e.classid = '{catalog}'::regclass AND e.objid = o.oid AND e.deptype = 'e')
        """;

    internal async Task<IDatabaseStructure> ReadAsync()
    {
        // All the queries see the database at the same moment.
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        await ExecuteAsync("SET TRANSACTION READ ONLY");
        // Without a search path, PostgreSQL writes the schema of every object, whatever the settings of the user.
        await ExecuteAsync("SET LOCAL search_path = ''");

        await ReadTablesAsync();
        await ReadViewsAsync();
        await ReadColumnsAsync();
        await ReadPrimaryKeysAsync();
        await ReadForeignKeysAsync();
        await ReadIndexesAsync();
        await ReadUniqueConstraintsAsync();
        await ReadCheckConstraintsAsync();
        await ReadTriggersAsync();
        await ReadStoredProceduresAsync();
        await ReadFunctionsAsync();
        await ReadParametersAsync();
        await ReadDependenciesAsync();

        // The catalogs of PostgreSQL are visible to everyone.
        var structure = factory.CreateDatabaseStructure(CreateSchemas());
        foreach (var kind in Enum.GetValues<StructureKindEnum>())
            structure.Readings.Add(kind, factory.CreateStructureReading(ReadingStateEnum.Complete, null));
        structure.SpecificKinds = await new SpecificObjectReader(connection, factory, UserSchemaCondition, GetExtensionCondition, Tables, Views).ReadAsync();
        return structure;
    }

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

    // Tables, partitioned tables with their partitions, and foreign tables.
    private Task ReadTablesAsync()
    {
        var query = $"""
            SELECT o.oid, n.nspname::text, o.relname::text,
                CASE o.relkind WHEN 'f' THEN 'Foreign table' WHEN 'p' THEN 'Partitioned table' END, pg_get_partkeydef(o.oid),
                (SELECT string_agg(i.inhparent::regclass::text, ', ' ORDER BY i.inhseqno) FROM pg_inherits i WHERE i.inhrelid = o.oid),
                pg_get_expr(o.relpartbound, o.oid), CASE WHEN o.relpersistence = 'u' THEN 'No' END,
                CASE WHEN o.relforcerowsecurity THEN 'Enabled, also for the owner' WHEN o.relrowsecurity THEN 'Enabled' END,
                (SELECT string_agg(k.text, ', ' ORDER BY k.text) FROM unnest(o.reloptions) AS k(text))
            FROM pg_class o JOIN pg_namespace n ON n.oid = o.relnamespace
            WHERE o.relkind IN ('r', 'p', 'f') AND {UserSchemaCondition} AND {GetExtensionCondition("pg_class")}
            ORDER BY n.nspname, o.relname
            """;
        return ReadAsync(query, row =>
        {
            var table = factory.CreateTable(row.GetString(1), row.GetString(2), [], null, []);
            Tables.Add(GetId(row, 0), table);
            Add(table, PropertyNames.Kind, GetText(row, 3));
            Add(table, PropertyNames.PartitionKey, GetText(row, 4), true);
            Add(table, row.IsDBNull(6) ? PropertyNames.InheritsFrom : PropertyNames.PartitionOf, GetText(row, 5), true);
            Add(table, PropertyNames.PartitionRows, GetText(row, 6), true);
            Add(table, PropertyNames.SafeAfterCrash, GetText(row, 7));
            Add(table, PropertyNames.RowSecurity, GetText(row, 8));
            Add(table, PropertyNames.StorageOptions, GetText(row, 9));
        });
    }

    // Without value, the object does not have this characteristic.
    private void Add(ISpecificDetails owner, string name, string? value, bool isSql = false)
    {
        if (value is null)
            return;

        var property = factory.CreateSpecificProperty(name, value);
        property.IsSql = isSql;
        owner.SpecificProperties.Add(property);
    }

    private static string GetText(bool value) => value ? "Yes" : "No";

    // PostgreSQL does not keep the original text of a view. It writes the query again, without the CREATE statement.
    private Task ReadViewsAsync()
    {
        var query = $"""
            SELECT o.oid, n.nspname::text, o.relname::text,
                format('CREATE %s %I.%I%s AS%s', CASE o.relkind WHEN 'm' THEN 'MATERIALIZED VIEW' ELSE 'VIEW' END, n.nspname, o.relname,
                    ' WITH (' || array_to_string(o.reloptions, ', ') || ')', E'\n' || pg_get_viewdef(o.oid, true))
            FROM pg_class o JOIN pg_namespace n ON n.oid = o.relnamespace
            WHERE o.relkind IN ('v', 'm') AND {UserSchemaCondition} AND {GetExtensionCondition("pg_class")}
            ORDER BY n.nspname, o.relname
            """;
        return ReadAsync(query, row =>
            Views.Add(GetId(row, 0), factory.CreateView(row.GetString(1), row.GetString(2), [], row.GetString(3))));
    }

    private Task ReadColumnsAsync()
    {
        // A type made with CREATE DOMAIN can also refuse the empty values.
        // The type "serial" is a default value that reads a sequence which belongs to the column.
        var query = """
            SELECT a.attrelid, a.attnum, a.attname::text, format_type(a.atttypid, a.atttypmod), NOT (a.attnotnull OR t.typnotnull),
                a.attgenerated <> '', pg_get_expr(d.adbin, d.adrelid),
                a.attidentity <> '' OR EXISTS
                    (SELECT 1 FROM pg_depend u JOIN pg_depend s ON s.classid = 'pg_class'::regclass AND s.objid = u.refobjid
                        AND s.refclassid = 'pg_class'::regclass AND s.refobjid = a.attrelid AND s.refobjsubid = a.attnum AND s.deptype = 'a'
                     JOIN pg_class q ON q.oid = u.refobjid AND q.relkind = 'S'
                     WHERE u.classid = 'pg_attrdef'::regclass AND u.objid = d.oid AND u.refclassid = 'pg_class'::regclass),
                CASE a.attidentity WHEN 'a' THEN 'GENERATED ALWAYS' WHEN 'd' THEN 'GENERATED BY DEFAULT' END, q.seqstart, q.seqincrement,
                CASE a.attgenerated WHEN 's' THEN 'Yes' WHEN 'v' THEN 'No' END,
                (SELECT format('%I.%I', cn.nspname, co.collname) FROM pg_collation co JOIN pg_namespace cn ON cn.oid = co.collnamespace
                 WHERE co.oid = a.attcollation AND a.attcollation <> t.typcollation)
            FROM pg_attribute a
            JOIN pg_class o ON o.oid = a.attrelid
            JOIN pg_type t ON t.oid = a.atttypid
            LEFT JOIN pg_attrdef d ON d.adrelid = a.attrelid AND d.adnum = a.attnum
            LEFT JOIN LATERAL
                (SELECT s.seqstart, s.seqincrement FROM pg_depend u JOIN pg_sequence s ON s.seqrelid = u.objid
                 WHERE u.classid = 'pg_class'::regclass AND u.refclassid = 'pg_class'::regclass AND u.refobjid = a.attrelid AND u.refobjsubid = a.attnum
                    AND u.deptype IN ('a', 'i')
                 ORDER BY u.objid LIMIT 1) q ON true
            WHERE o.relkind IN ('r', 'p', 'f', 'v', 'm') AND a.attnum > 0 AND NOT a.attisdropped
            ORDER BY a.attrelid, a.attnum
            """;
        return ReadAsync(query, row =>
        {
            var id = GetId(row, 0);
            var column = factory.CreateColumn(row.GetString(2), row.GetString(3), row.GetBoolean(4));
            if (Views.TryGetValue(id, out var view))
            {
                view.Columns.Add(column);
                ViewColumns.Add((id, row.GetInt16(1)), column);
            }
            else if (Tables.TryGetValue(id, out var table))
            {
                table.Columns.Add(column);
                Columns.Add((id, row.GetInt16(1)), column);
                column.IsComputed = row.GetBoolean(5);
                column.IsAutoIncrement = row.GetBoolean(7);
                if (column.IsComputed)
                    column.ComputedExpression = ExpressionText.RemoveParentheses(GetText(row, 6));
                else
                    column.DefaultExpression = ExpressionText.RemoveParentheses(GetText(row, 6));

                // The last number given changes each time the table is used, so it is not read.
                if (column.IsAutoIncrement)
                {
                    Add(column, PropertyNames.AutoIncrementKind, GetText(row, 8) ?? PropertyNames.Serial);
                    Add(column, PropertyNames.AutoIncrementStart, row.IsDBNull(9) ? null : row.GetInt64(9).ToString(CultureInfo.InvariantCulture));
                    Add(column, PropertyNames.AutoIncrementStep, row.IsDBNull(10) ? null : row.GetInt64(10).ToString(CultureInfo.InvariantCulture));
                }
                Add(column, PropertyNames.IsStored, GetText(row, 11));
                Add(column, PropertyNames.Collation, GetText(row, 12));
            }
        });
    }

    // Some columns came with PostgreSQL 15 or 18. As JSON, a missing one is empty instead of an error.
    private static string ConstraintColumns { get; set; } = """
        CASE WHEN c.condeferred THEN 'Yes, at the end of the transaction by default' WHEN c.condeferrable THEN 'Yes, on demand' ELSE 'No' END,
            (SELECT string_agg(a.attname::text, ', ' ORDER BY a.attname) FROM pg_index i
             CROSS JOIN LATERAL unnest(i.indkey::int2[]) WITH ORDINALITY AS m(id, position) JOIN pg_attribute a ON a.attrelid = i.indrelid AND a.attnum = m.id
             WHERE i.indexrelid = c.conindid AND m.position > i.indnkeyatts AND c.contype IN ('p', 'u')),
            (SELECT CASE WHEN to_jsonb(i) ->> 'indnullsnotdistinct' = 'true' THEN 'Yes' END FROM pg_index i WHERE i.indexrelid = c.conindid AND c.contype = 'u'),
            c.convalidated, COALESCE(to_jsonb(c) ->> 'conenforced', 'true') = 'true', CASE WHEN to_jsonb(c) ->> 'conperiod' = 'true' THEN 'Yes' END,
            (SELECT string_agg(a.attname::text, ', ' ORDER BY a.attname) FROM jsonb_array_elements_text(CASE WHEN jsonb_typeof(to_jsonb(c) -> 'confdelsetcols') = 'array' THEN to_jsonb(c) -> 'confdelsetcols' END) AS d(id)
             JOIN pg_attribute a ON a.attrelid = c.conrelid AND a.attnum = d.id::int2)
        """;

    /// <param name="index">Position of the first of the <see cref="ConstraintColumns"/>.</param>
    private void AddConstraintProperties(ISpecificDetails constraint, NpgsqlDataReader row, int index)
    {
        if (constraint is not ICheckConstraint)
            Add(constraint, PropertyNames.CheckedLater, row.GetString(index));
        Add(constraint, PropertyNames.IncludedColumns, GetText(row, index + 1));
        Add(constraint, PropertyNames.EqualNulls, GetText(row, index + 2));
        Add(constraint, PropertyNames.EndsWithPeriod, GetText(row, index + 5));
        Add(constraint, PropertyNames.DeleteActionColumns, GetText(row, index + 6));
        if (constraint is IForeignKey or ICheckConstraint)
        {
            Add(constraint, PropertyNames.Enabled, GetText(row.GetBoolean(index + 4)));
            Add(constraint, PropertyNames.AllRowsChecked, GetText(row.GetBoolean(index + 3)));
        }
    }

    private Task ReadPrimaryKeysAsync()
    {
        var query = $"""
            SELECT c.conrelid, c.conname::text, k.id, {ConstraintColumns}
            FROM pg_constraint c CROSS JOIN LATERAL unnest(c.conkey) WITH ORDINALITY AS k(id, position)
            WHERE c.contype = 'p'
            ORDER BY c.conrelid, k.position
            """;
        return ReadAsync(query, row =>
        {
            if (!Columns.TryGetValue((GetId(row, 0), row.GetInt16(2)), out var column))
                return;

            var table = Tables[GetId(row, 0)];
            if (table.PrimaryKey is null)
            {
                table.PrimaryKey = factory.CreatePrimaryKey(row.GetString(1), []);
                AddConstraintProperties(table.PrimaryKey, row, 3);
            }
            table.PrimaryKey.Columns.Add(column);
        });
    }

    private Task ReadForeignKeysAsync()
    {
        // PostgreSQL copies a foreign key to each partition, on both sides. Only the one that was created is read.
        var query = $"""
            SELECT c.oid, c.conname::text, c.conrelid, k.source_id, c.confrelid, k.referenced_id, c.confdeltype::text, c.confupdtype::text,
                CASE c.confmatchtype WHEN 'f' THEN 'FULL' END, {ConstraintColumns}
            FROM pg_constraint c CROSS JOIN LATERAL unnest(c.conkey, c.confkey) WITH ORDINALITY AS k(source_id, referenced_id, position)
            WHERE c.contype = 'f' AND c.conparentid = 0
            ORDER BY c.conname, c.oid, k.position
            """;
        var foreignKeys = new Dictionary<uint, IForeignKey>();
        return ReadAsync(query, row =>
        {
            var name = row.GetString(1);
            if (!Columns.TryGetValue((GetId(row, 2), row.GetInt16(3)), out var source))
                return;

            var table = Tables[GetId(row, 2)];
            if (!Columns.TryGetValue((GetId(row, 4), row.GetInt16(5)), out var referenced))
            {
                logger.Log(LogLevelEnum.Warning,
                    $"Foreign key '{name}' of table '{table.Name}' ignored: the referenced table belongs to an extension.");
                return;
            }

            if (!foreignKeys.TryGetValue(GetId(row, 0), out var foreignKey))
            {
                foreignKey = factory.CreateForeignKey(name, Tables[GetId(row, 4)], []);
                foreignKey.DeleteAction = GetAction(row.GetString(6));
                foreignKey.UpdateAction = GetAction(row.GetString(7));
                Add(foreignKey, PropertyNames.Match, GetText(row, 8));
                AddConstraintProperties(foreignKey, row, 9);
                foreignKeys.Add(GetId(row, 0), foreignKey);
                table.ForeignKeys.Add(foreignKey);
            }
            foreignKey.ColumnPairs.Add((source, referenced));
        });
    }

    private static ReferentialActionEnum GetAction(string action) => action switch
    {
        "r" => ReferentialActionEnum.Restrict,
        "c" => ReferentialActionEnum.Cascade,
        "n" => ReferentialActionEnum.SetNull,
        "d" => ReferentialActionEnum.SetDefault,
        _ => ReferentialActionEnum.NoAction
    };

    private Task ReadIndexesAsync()
    {
        // PostgreSQL copies an index to each partition. Only the one that was created is read.
        // The indexes of the primary keys, of the unique constraints and of the exclusion constraints belong to them.
        // The options of a column are bits, and the first one means "descending".
        var query = $"""
            SELECT i.indrelid, i.indexrelid, o.relname::text, i.indisunique, pg_get_expr(i.indpred, i.indrelid), pg_get_indexdef(i.indexrelid),
                k.column_id, CASE WHEN k.column_id = 0 THEN pg_get_indexdef(i.indexrelid, k.position::int, false) END, (k.options & 1) = 1,
                m.amname::text, i.indisvalid,
                (SELECT string_agg(a.attname::text, ', ' ORDER BY a.attname) FROM unnest(i.indkey::int2[]) WITH ORDINALITY AS c(id, position)
                 JOIN pg_attribute a ON a.attrelid = i.indrelid AND a.attnum = c.id WHERE c.position > i.indnkeyatts)
            FROM pg_index i
            JOIN pg_class o ON o.oid = i.indexrelid
            JOIN pg_am m ON m.oid = o.relam
            CROSS JOIN LATERAL unnest(i.indkey::int2[], i.indoption::int2[]) WITH ORDINALITY AS k(column_id, options, position)
            WHERE k.position <= i.indnkeyatts AND NOT o.relispartition AND {GetExtensionCondition("pg_class")}
                AND NOT EXISTS (SELECT 1 FROM pg_constraint c WHERE c.conindid = i.indexrelid AND c.contype IN ('p', 'u', 'x'))
            ORDER BY i.indrelid, o.relname, k.position
            """;
        var indexes = new Dictionary<uint, IIndex>();
        return ReadAsync(query, row =>
        {
            var ownerId = GetId(row, 0);
            var owner = Tables.TryGetValue(ownerId, out var table) ? table.Indexes : Views.TryGetValue(ownerId, out var view) ? view.Indexes : null;
            if (owner is null)
                return;

            if (!indexes.TryGetValue(GetId(row, 1), out var index))
            {
                index = factory.CreateIndex(row.GetString(2), row.GetBoolean(3), []);
                index.FilterExpression = ExpressionText.RemoveParentheses(GetText(row, 4));
                index.IsFiltered = index.FilterExpression is not null;
                index.Definition = row.GetString(5);
                Add(index, PropertyNames.IndexKind, row.GetString(9));
                Add(index, PropertyNames.CanBeUsed, GetText(row.GetBoolean(10)));
                Add(index, PropertyNames.IncludedColumns, GetText(row, 11));
                indexes.Add(GetId(row, 1), index);
                owner.Add(index);
            }

            var columnId = (ownerId, row.GetInt16(6));
            var column = Columns.TryGetValue(columnId, out var found) || ViewColumns.TryGetValue(columnId, out found) ? found : null;
            index.Columns.Add(factory.CreateIndexColumn(column, ExpressionText.RemoveParentheses(GetText(row, 7)), row.GetBoolean(8)));
        });
    }

    // PostgreSQL proposes a name for a constraint without name, and does not record it.
    private Task ReadUniqueConstraintsAsync()
    {
        var query = $"""
            SELECT c.conrelid, c.oid, c.conname::text, k.id, {ConstraintColumns}
            FROM pg_constraint c CROSS JOIN LATERAL unnest(c.conkey) WITH ORDINALITY AS k(id, position)
            WHERE c.contype = 'u' AND c.conparentid = 0
            ORDER BY c.conrelid, c.conname, k.position
            """;
        var constraints = new Dictionary<uint, IUniqueConstraint>();
        return ReadAsync(query, row =>
        {
            if (!Columns.TryGetValue((GetId(row, 0), row.GetInt16(3)), out var column))
                return;

            if (!constraints.TryGetValue(GetId(row, 1), out var constraint))
            {
                constraint = factory.CreateUniqueConstraint(row.GetString(2), []);
                AddConstraintProperties(constraint, row, 4);
                constraints.Add(GetId(row, 1), constraint);
                Tables[GetId(row, 0)].UniqueConstraints.Add(constraint);
            }
            constraint.Columns.Add(column);
        });
    }

    private Task ReadCheckConstraintsAsync()
    {
        // A partition receives the constraints of its table, which are not local.
        var query = $"""
            SELECT c.conrelid, c.conname::text, pg_get_expr(c.conbin, c.conrelid), CASE WHEN c.connoinherit THEN 'No' END, {ConstraintColumns}
            FROM pg_constraint c
            WHERE c.contype = 'c' AND c.conrelid <> 0 AND c.conislocal
            ORDER BY c.conrelid, c.conname
            """;
        return ReadAsync(query, row =>
        {
            if (!Tables.TryGetValue(GetId(row, 0), out var table))
                return;

            var constraint = factory.CreateCheckConstraint(row.GetString(1), ExpressionText.RemoveParentheses(GetText(row, 2)));
            Add(constraint, PropertyNames.Inherited, GetText(row, 3));
            AddConstraintProperties(constraint, row, 4);
            table.CheckConstraints.Add(constraint);
        });
    }

    private Task ReadTriggersAsync()
    {
        // PostgreSQL creates internal triggers for the foreign keys, and copies a trigger to each partition.
        var query = $"""
            SELECT o.tgrelid, o.tgname::text, o.tgtype, o.tgenabled <> 'D', pg_get_triggerdef(o.oid)
            FROM pg_trigger o
            WHERE NOT o.tgisinternal AND o.tgparentid = 0 AND {GetExtensionCondition("pg_trigger")}
            ORDER BY o.tgrelid, o.tgname
            """;
        return ReadAsync(query, row =>
        {
            var ownerId = GetId(row, 0);
            var owner = Tables.TryGetValue(ownerId, out var table) ? table.Triggers : Views.TryGetValue(ownerId, out var view) ? view.Triggers : null;
            if (owner is null)
                return;

            var type = row.GetInt16(2);
            var trigger = factory.CreateTrigger(row.GetString(1), GetTiming(type), GetEvents(type), row.GetString(4));
            trigger.IsEnabled = row.GetBoolean(3);
            if ((type & 32) != 0)
                Add(trigger, PropertyNames.OtherEvent, "TRUNCATE");
            owner.Add(trigger);
        });
    }

    // The type of a trigger is a set of bits: 2 before, 4 insert, 8 delete, 16 update, 32 truncate, 64 instead of.
    private static TriggerTimingEnum GetTiming(short type) => (type & 64) != 0 ? TriggerTimingEnum.InsteadOf
        : (type & 2) != 0 ? TriggerTimingEnum.Before : TriggerTimingEnum.After;

    private static IList<TriggerEventEnum> GetEvents(short type) => new (int Bit, TriggerEventEnum Event)[]
        {
            (4, TriggerEventEnum.Insert), (16, TriggerEventEnum.Update), (8, TriggerEventEnum.Delete)
        }
        .Where(item => (type & item.Bit) != 0)
        .Select(item => item.Event)
        .ToList();

    private Task ReadStoredProceduresAsync() => ReadRoutinesAsync("'p'", (id, schema, name, definition, error) =>
    {
        var procedure = factory.CreateStoredProcedure(schema, name, [], definition);
        procedure.DependenciesError = error;
        StoredProcedures.Add(id, procedure);
    });

    private Task ReadFunctionsAsync() => ReadRoutinesAsync("'f', 'w', 'a'", (id, schema, name, definition, error) =>
    {
        var function = factory.CreateFunction(schema, name, definition);
        function.DependenciesError = error;
        Functions.Add(id, function);
    });

    /// <param name="kinds">"p" for the procedures, "f" for the functions, "w" for the window functions and "a" for the aggregates.</param>
    private Task ReadRoutinesAsync(string kinds, Action<uint, string, string, string?, string?> add)
    {
        // Several routines can share a name. The types of their parameters then distinguish them.
        // PostgreSQL creates some functions with each range type, and they belong to this type.
        // An aggregate has no SQL text. It depends on the functions that compute it, and PostgreSQL records them.
        var query = $"""
            SELECT o.oid, n.nspname::text,
                CASE WHEN count(*) OVER (PARTITION BY o.pronamespace, o.proname) > 1
                    THEN format('%s(%s)', o.proname, oidvectortypes(o.proargtypes)) ELSE o.proname::text END,
                CASE WHEN o.prokind <> 'a' THEN pg_get_functiondef(o.oid) END,
                CASE WHEN o.prokind <> 'a' AND o.prosqlbody IS NULL THEN l.lanname::text END
            FROM pg_proc o
            JOIN pg_namespace n ON n.oid = o.pronamespace
            JOIN pg_language l ON l.oid = o.prolang
            WHERE o.prokind IN ({kinds}) AND {UserSchemaCondition} AND {GetExtensionCondition("pg_proc")} AND NOT EXISTS
                (SELECT 1 FROM pg_depend y WHERE y.classid = 'pg_proc'::regclass AND y.objid = o.oid AND y.refclassid = 'pg_type'::regclass AND y.deptype = 'i')
            ORDER BY n.nspname, o.proname, oidvectortypes(o.proargtypes)
            """;
        return ReadAsync(query, row => add(GetId(row, 0), row.GetString(1), row.GetString(2), GetText(row, 3),
            row.IsDBNull(4) ? null : GetUnknownReason(row.GetString(4))));
    }

    private static string GetUnknownReason(string language) =>
        $"PostgreSQL does not record what a body in the language \"{language}\" uses. It records it only for a SQL body written with BEGIN ATOMIC.";

    private Task ReadParametersAsync()
    {
        // PostgreSQL accepts a parameter without name, and an output parameter with the name of an input one.
        var query = """
            SELECT o.oid, k.position, COALESCE(o.proargnames[k.position], ''), format_type(k.type_id, NULL), COALESCE(o.proargmodes[k.position], 'i')::text
            FROM pg_proc o
            CROSS JOIN LATERAL unnest(COALESCE(o.proallargtypes, o.proargtypes::oid[])) WITH ORDINALITY AS k(type_id, position)
            WHERE o.prokind = 'p'
            ORDER BY o.oid, k.position
            """;
        return ReadAsync(query, row =>
        {
            if (!StoredProcedures.TryGetValue(GetId(row, 0), out var procedure))
                return;

            var name = row.GetString(2);
            if (name.Length == 0 || procedure.Parameters.Any(parameter => parameter.Name == name))
                name = $"${row.GetInt64(1)}";
            var direction = row.GetString(4) switch
            {
                "o" => ParameterDirectionEnum.Output,
                "b" => ParameterDirectionEnum.InputOutput,
                _ => ParameterDirectionEnum.Input
            };
            procedure.Parameters.Add(factory.CreateProcedureParameter(name, row.GetString(3), direction));
        });
    }

    private async Task ReadDependenciesAsync()
    {
        // The oid of a table and the one of a function can be equal, so the catalog is needed too.
        var sources = new Dictionary<(uint Id, bool IsRoutine), IDependentObject>();
        foreach (var (id, view) in Views)
            sources.Add((id, false), view);
        foreach (var (id, procedure) in StoredProcedures)
            sources.Add((id, true), procedure);
        foreach (var (id, function) in Functions)
            sources.Add((id, true), function);
        foreach (var item in sources.Values.Where(item => item.DependenciesError is null))
            item.Dependencies = factory.CreateDependencies([], [], [], []);

        // The query of a view is a rule of this view. There is one row for each column, or one without column when none is used.
        // A row used as a whole, for example "SELECT o FROM orders o", is only visible in the parsed text, as the column 0.
        var query = """
            SELECT DISTINCT r.ev_class, false, d.refobjid, d.refclassid = 'pg_proc'::regclass, d.refobjsubid, r.ev_action::text LIKE '%:varattno 0 %'
            FROM pg_rewrite r
            JOIN pg_depend d ON d.classid = 'pg_rewrite'::regclass AND d.objid = r.oid
            LEFT JOIN pg_class u ON d.refclassid = 'pg_class'::regclass AND u.oid = d.refobjid
            WHERE r.ev_type = '1' AND (d.refclassid = 'pg_proc'::regclass OR (u.relkind IN ('r', 'p', 'f', 'v', 'm') AND u.oid <> r.ev_class))
            UNION
            SELECT o.oid, true, d.refobjid, d.refclassid = 'pg_proc'::regclass, d.refobjsubid, COALESCE(o.prosqlbody::text LIKE '%:varattno 0 %', false)
            FROM pg_proc o
            JOIN pg_depend d ON d.classid = 'pg_proc'::regclass AND d.objid = o.oid AND d.deptype = 'n'
            LEFT JOIN pg_class u ON d.refclassid = 'pg_class'::regclass AND u.oid = d.refobjid
            WHERE (o.prosqlbody IS NOT NULL OR o.prokind = 'a')
                AND (d.refclassid = 'pg_proc'::regclass OR u.relkind IN ('r', 'p', 'f', 'v', 'm'))
            ORDER BY 1, 2, 3, 4, 5
            """;
        var ignoredCount = 0;
        var added = new HashSet<(uint, bool, uint, bool)>();
        await ReadAsync(query, row =>
        {
            var (id, isRoutine) = (GetId(row, 2), row.GetBoolean(3));
            if (!sources.TryGetValue((GetId(row, 0), row.GetBoolean(1)), out var source) || source.Dependencies is not { } dependencies)
                return;
            if (added.Add((GetId(row, 0), row.GetBoolean(1), id, isRoutine)) && !AddDependency(dependencies, id, isRoutine))
                ignoredCount++;
            if (!isRoutine && Tables.TryGetValue(id, out var table))
                AddUsedColumn(dependencies, table, Columns.TryGetValue((id, (short)row.GetInt32(4)), out var column) ? column : null, row.GetBoolean(5));
        });

        if (ignoredCount > 0)
            logger.Log(LogLevelEnum.Information,
                $"Some objects used by the views, the stored procedures and the functions are ignored ({ignoredCount}). They belong to PostgreSQL or to an extension.");
    }

    // The system columns are not in the structure.
    private static void AddUsedColumn(IDependencies dependencies, ITable table, IColumn? column, bool hasWholeRow)
    {
        if (!dependencies.UsedColumns.TryGetValue(table, out var columns))
            dependencies.UsedColumns.Add(table, columns = hasWholeRow ? null : []);
        if (column is not null)
            columns?.Add(column);
    }

    private bool AddDependency(IDependencies dependencies, uint id, bool isRoutine)
    {
        if (!isRoutine && Tables.TryGetValue(id, out var table))
            dependencies.Tables.Add(table);
        else if (!isRoutine && Views.TryGetValue(id, out var view))
            dependencies.Views.Add(view);
        else if (isRoutine && StoredProcedures.TryGetValue(id, out var procedure))
            dependencies.StoredProcedures.Add(procedure);
        else if (isRoutine && Functions.TryGetValue(id, out var function))
            dependencies.Functions.Add(function);
        else
            return false;

        return true;
    }

    private static uint GetId(NpgsqlDataReader row, int index) => row.GetFieldValue<uint>(index);

    private static string? GetText(NpgsqlDataReader row, int index) => row.IsDBNull(index) ? null : row.GetString(index);

    private async Task ExecuteAsync(string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    private async Task ReadAsync(string query, Action<NpgsqlDataReader> readRow)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = query;
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            readRow(reader);
    }
}
