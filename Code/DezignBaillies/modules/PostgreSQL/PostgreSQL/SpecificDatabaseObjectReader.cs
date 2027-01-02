using System.Globalization;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Structure;
using Npgsql;

namespace PostgreSQL;

/// <summary>Reads the objects that the domain does not describe. Nothing here changes when the database is only used.</summary>
/// <param name="schemaCondition">Keeps the schemas of the user, with the alias "n".</param>
/// <param name="getExtensionCondition">Ignores the objects of an extension, with the alias "o".</param>
internal class SpecificDatabaseObjectReader(NpgsqlConnection connection, IEntityFactory factory, string schemaCondition, Func<string, string> getExtensionCondition,
    IDictionary<uint, ITable> tables, IDictionary<uint, IView> views)
{
    internal async Task ReadAsync(IDatabaseStructure structure)
    {
        Add(structure, SpecificDatabaseObjectTypeNames.Sequence, "Sequences", await ReadSequencesAsync());
        Add(structure, SpecificDatabaseObjectTypeNames.Type, "Types", [.. await ReadEnumsAsync(), .. await ReadCompositeTypesAsync(), .. await ReadDomainsAsync(), .. await ReadRangesAsync()]);
        Add(structure, SpecificDatabaseObjectTypeNames.ExclusionConstraint, "Exclusion constraints", await ReadExclusionConstraintsAsync());
        Add(structure, SpecificDatabaseObjectTypeNames.Rule, "Rules", await ReadRulesAsync());
        Add(structure, SpecificDatabaseObjectTypeNames.Policy, "Row security policies", await ReadPoliciesAsync());
        Add(structure, SpecificDatabaseObjectTypeNames.Extension, "Extensions", await ReadExtensionsAsync());
        Add(structure, SpecificDatabaseObjectTypeNames.EventTrigger, "Event triggers", await ReadEventTriggersAsync());
    }

    // The catalogs of PostgreSQL are visible to everyone.
    private void Add(IDatabaseStructure structure, string type, string pluralName, IList<ISpecificDatabaseObject> objects)
    {
        structure.SpecificDatabaseObjectReadings.Add(factory.CreateSpecificDatabaseObjectReading(type, pluralName, ReadingStateEnum.Complete, null));
        foreach (var item in objects)
            structure.SpecificDatabaseObjects.Add(item);
    }

    private ISpecificDatabaseObject Create(string type, string? schemaName, string name, params IEnumerable<ISpecificDatabaseObjectProperty?> properties) =>
        factory.CreateSpecificDatabaseObject(type, schemaName, name, properties.OfType<ISpecificDatabaseObjectProperty>().ToList(), null);

    private ISpecificDatabaseObjectProperty CreateProperty(string name, string? value, bool isMinor = false)
    {
        var property = factory.CreateSpecificDatabaseObjectProperty(name, value);
        property.IsMinor = isMinor;
        return property;
    }

    // Without text, the object does not have this characteristic.
    private ISpecificDatabaseObjectProperty? CreateSql(string name, string? value)
    {
        if (value is null)
            return null;

        var property = CreateProperty(name, value);
        property.IsSql = true;
        return property;
    }

    private static string GetText(bool value) => value ? "Yes" : "No";

    private static string? GetText(NpgsqlDataReader row, int index) => row.IsDBNull(index) ? null : row.GetString(index);

    private Task<IList<ISpecificDatabaseObject>> ReadSequencesAsync()
    {
        // The last number changes each time one is taken, so it is not read. The sequence of an auto-increment column is described with this column.
        var query = $"""
            SELECT n.nspname::text, o.relname::text, format_type(s.seqtypid, NULL), s.seqstart, s.seqincrement, s.seqmin, s.seqmax, s.seqcycle, s.seqcache
            FROM pg_sequence s JOIN pg_class o ON o.oid = s.seqrelid JOIN pg_namespace n ON n.oid = o.relnamespace
            WHERE {schemaCondition} AND {getExtensionCondition("pg_class")} AND NOT EXISTS
                (SELECT 1 FROM pg_depend d WHERE d.classid = 'pg_class'::regclass AND d.objid = o.oid AND d.refclassid = 'pg_class'::regclass AND d.deptype IN ('a', 'i'))
            ORDER BY n.nspname, o.relname
            """;
        return ReadAsync(query, row => Create(SpecificDatabaseObjectTypeNames.Sequence, row.GetString(0), row.GetString(1),
            CreateProperty(PropertyNames.DataType, row.GetString(2)),
            CreateProperty(PropertyNames.Start, GetNumber(row, 3)),
            CreateProperty(PropertyNames.Increment, GetNumber(row, 4)),
            CreateProperty(PropertyNames.Minimum, GetNumber(row, 5)),
            CreateProperty(PropertyNames.Maximum, GetNumber(row, 6)),
            CreateProperty(PropertyNames.StartsAgain, GetText(row.GetBoolean(7))),
            CreateProperty(PropertyNames.Cache, GetNumber(row, 8), true)));
    }

    private static string GetNumber(NpgsqlDataReader row, int index) => row.GetInt64(index).ToString(CultureInfo.InvariantCulture);

    #region Types

    private Task<IList<ISpecificDatabaseObject>> ReadEnumsAsync()
    {
        var query = $"""
            SELECT n.nspname::text, o.typname::text, (SELECT string_agg(quote_literal(e.enumlabel), ', ' ORDER BY e.enumsortorder) FROM pg_enum e WHERE e.enumtypid = o.oid)
            FROM pg_type o JOIN pg_namespace n ON n.oid = o.typnamespace
            WHERE o.typtype = 'e' AND {schemaCondition} AND {getExtensionCondition("pg_type")}
            ORDER BY n.nspname, o.typname
            """;
        return ReadAsync(query, row => Create(SpecificDatabaseObjectTypeNames.Type, row.GetString(0), row.GetString(1), CreateProperty(PropertyNames.Kind, PropertyNames.Enumeration), CreateProperty(PropertyNames.Values, GetText(row, 2))));
    }

    private Task<IList<ISpecificDatabaseObject>> ReadCompositeTypesAsync()
    {
        // Each table also has a type with its name, which is not in this list.
        var query = $"""
            SELECT n.nspname::text, o.typname::text,
                (SELECT string_agg(format('%I %s', a.attname, format_type(a.atttypid, a.atttypmod)), ', ' ORDER BY a.attnum)
                 FROM pg_attribute a WHERE a.attrelid = o.typrelid AND a.attnum > 0 AND NOT a.attisdropped)
            FROM pg_type o JOIN pg_namespace n ON n.oid = o.typnamespace JOIN pg_class c ON c.oid = o.typrelid
            WHERE o.typtype = 'c' AND c.relkind = 'c' AND {schemaCondition} AND {getExtensionCondition("pg_type")}
            ORDER BY n.nspname, o.typname
            """;
        return ReadAsync(query, row => Create(SpecificDatabaseObjectTypeNames.Type, row.GetString(0), row.GetString(1), CreateProperty(PropertyNames.Kind, PropertyNames.CompositeType), CreateProperty(PropertyNames.Attributes, GetText(row, 2))));
    }

    private Task<IList<ISpecificDatabaseObject>> ReadDomainsAsync()
    {
        // PostgreSQL 18 also lists NOT NULL with the constraints.
        var query = $"""
            SELECT n.nspname::text, o.typname::text, format_type(o.typbasetype, o.typtypmod), o.typnotnull, o.typdefault,
                (SELECT string_agg(pg_get_constraintdef(c.oid), '; ' ORDER BY pg_get_constraintdef(c.oid)) FROM pg_constraint c WHERE c.contypid = o.oid AND c.contype = 'c')
            FROM pg_type o JOIN pg_namespace n ON n.oid = o.typnamespace
            WHERE o.typtype = 'd' AND {schemaCondition} AND {getExtensionCondition("pg_type")}
            ORDER BY n.nspname, o.typname
            """;
        return ReadAsync(query, row => Create(SpecificDatabaseObjectTypeNames.Type, row.GetString(0), row.GetString(1),
            CreateProperty(PropertyNames.Kind, PropertyNames.Domain),
            CreateProperty(PropertyNames.BaseType, row.GetString(2)),
            CreateProperty(PropertyNames.AcceptsNull, GetText(!row.GetBoolean(3))),
            CreateSql(PropertyNames.DefaultValue, GetText(row, 4)),
            CreateSql(PropertyNames.CheckConstraint, GetText(row, 5))));
    }

    private Task<IList<ISpecificDatabaseObject>> ReadRangesAsync()
    {
        var query = $"""
            SELECT n.nspname::text, o.typname::text, format_type(r.rngsubtype, NULL)
            FROM pg_range r JOIN pg_type o ON o.oid = r.rngtypid JOIN pg_namespace n ON n.oid = o.typnamespace
            WHERE {schemaCondition} AND {getExtensionCondition("pg_type")}
            ORDER BY n.nspname, o.typname
            """;
        return ReadAsync(query, row => Create(SpecificDatabaseObjectTypeNames.Type, row.GetString(0), row.GetString(1), CreateProperty(PropertyNames.Kind, PropertyNames.Range), CreateProperty(PropertyNames.LimitType, row.GetString(2))));
    }

    #endregion

    #region Objects of a table or of a view

    // PostgreSQL copies a constraint to each partition. Only the one that was created is read.
    private Task<IList<ISpecificDatabaseObject>> ReadExclusionConstraintsAsync() => ReadOwnedAsync("""
        SELECT c.conrelid, c.conname::text, pg_get_constraintdef(c.oid)
        FROM pg_constraint c
        WHERE c.contype = 'x' AND c.conparentid = 0
        ORDER BY c.conrelid, c.conname
        """, row => Create(SpecificDatabaseObjectTypeNames.ExclusionConstraint, null, row.GetString(1), CreateSql(PropertyNames.Condition, row.GetString(2))));

    // The query of a view is also a rule, which is always named "_RETURN".
    private Task<IList<ISpecificDatabaseObject>> ReadRulesAsync() => ReadOwnedAsync("""
        SELECT r.ev_class, r.rulename::text, r.ev_enabled <> 'D', pg_get_ruledef(r.oid)
        FROM pg_rewrite r
        WHERE r.rulename <> '_RETURN'
        ORDER BY r.ev_class, r.rulename
        """, row =>
    {
        var rule = Create(SpecificDatabaseObjectTypeNames.Rule, null, row.GetString(1), CreateProperty(PropertyNames.Enabled, GetText(row.GetBoolean(2))));
        rule.Definition = row.GetString(3);
        return rule;
    });

    private Task<IList<ISpecificDatabaseObject>> ReadPoliciesAsync() => ReadOwnedAsync("""
        SELECT p.polrelid, p.polname::text, p.polpermissive, p.polcmd::text, pg_get_expr(p.polqual, p.polrelid), pg_get_expr(p.polwithcheck, p.polrelid),
            (SELECT string_agg(CASE k.id WHEN 0 THEN 'Everyone' ELSE pg_get_userbyid(k.id)::text END, ', ' ORDER BY pg_get_userbyid(k.id)) FROM unnest(p.polroles) AS k(id))
        FROM pg_policy p
        ORDER BY p.polrelid, p.polname
        """, row => Create(SpecificDatabaseObjectTypeNames.Policy, null, row.GetString(1),
        CreateProperty(PropertyNames.Statements, row.GetString(3) switch { "r" => "SELECT", "a" => "INSERT", "w" => "UPDATE", "d" => "DELETE", _ => PropertyNames.AllStatements }),
        CreateProperty(PropertyNames.Roles, GetText(row, 6)),
        CreateProperty(PropertyNames.SeveralPolicies, row.GetBoolean(2) ? PropertyNames.Permissive : PropertyNames.Restrictive),
        CreateSql(PropertyNames.VisibleRows, GetText(row, 4)),
        CreateSql(PropertyNames.AcceptedRows, GetText(row, 5))));

    #endregion

    #region Database

    private Task<IList<ISpecificDatabaseObject>> ReadExtensionsAsync() => ReadAsync("""
        SELECT o.extname::text, o.extversion, n.nspname::text
        FROM pg_extension o JOIN pg_namespace n ON n.oid = o.extnamespace
        ORDER BY o.extname
        """, row => Create(SpecificDatabaseObjectTypeNames.Extension, null, row.GetString(0), CreateProperty(PropertyNames.Version, row.GetString(1)), CreateProperty(PropertyNames.Schema, row.GetString(2))));

    private Task<IList<ISpecificDatabaseObject>> ReadEventTriggersAsync() => ReadAsync($"""
        SELECT o.evtname::text, o.evtevent::text, o.evtfoid::regprocedure::text, o.evtenabled <> 'D', array_to_string(o.evttags, ', ')
        FROM pg_event_trigger o
        WHERE {getExtensionCondition("pg_event_trigger")}
        ORDER BY o.evtname
        """, row => Create(SpecificDatabaseObjectTypeNames.EventTrigger, null, row.GetString(0),
        CreateProperty(PropertyNames.Event, row.GetString(1)),
        CreateSql(PropertyNames.Function, row.GetString(2)),
        CreateProperty(PropertyNames.Enabled, GetText(row.GetBoolean(3))),
        CreateSql(PropertyNames.OnlyFor, GetText(row, 4))));

    #endregion

    private async Task<IList<ISpecificDatabaseObject>> ReadAsync(string query, Func<NpgsqlDataReader, ISpecificDatabaseObject> create)
    {
        var objects = new List<ISpecificDatabaseObject>();
        await using var command = connection.CreateCommand();
        command.CommandText = query;
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            objects.Add(create(reader));
        return objects;
    }

    // The first column is the id of the table or of the view. The ones of PostgreSQL and of the extensions are not in the structure.
    private async Task<IList<ISpecificDatabaseObject>> ReadOwnedAsync(string query, Func<NpgsqlDataReader, ISpecificDatabaseObject> create)
    {
        var objects = await ReadAsync(query, row =>
        {
            var item = create(row);
            var id = row.GetFieldValue<uint>(0);
            item.Table = tables.TryGetValue(id, out var table) ? table : null;
            item.View = views.TryGetValue(id, out var view) ? view : null;
            return item;
        });
        return objects.Where(item => item.Table is not null || item.View is not null).ToList();
    }
}
