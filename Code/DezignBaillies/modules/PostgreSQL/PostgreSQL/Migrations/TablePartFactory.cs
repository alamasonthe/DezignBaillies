using DezignBaillies.Contracts.Structure;

namespace PostgreSQL.Migrations;

/// <summary>Writes the SQL of the parts of the tables and of the views of one structure.</summary>
internal class TablePartFactory(IDatabaseStructure structure)
{
    private static string Refusal { get; set; } = "PostgreSQL refuses it and nothing is changed.";

    internal IList<TablePart> GetParts(ITable table)
    {
        var name = SqlText.GetName(table);
        var isPartitioned = SqlText.GetProperty(table, PropertyNames.Kind) == PropertyNames.PartitionedTable;
        return
        [
            .. table.PrimaryKey is { } key ? [CreatePrimaryKey(key, table)] : Array.Empty<TablePart>(),
            .. table.UniqueConstraints.Select(constraint => CreateUnique(constraint, table)),
            .. table.CheckConstraints.Where(constraint => constraint.CheckClause is not null).Select(constraint => CreateCheck(constraint, name)),
            .. GetSpecificDatabaseObjects(SpecificDatabaseObjectTypeNames.ExclusionConstraint, table).Select(item => CreateExclusion(item, name)),
            .. table.Indexes.Where(index => index.Definition is not null).Select(index => CreateIndex(index, table.SchemaName, name, isPartitioned)),
            .. table.ForeignKeys.Select(item => CreateForeignKey(item, table)),
            .. table.Triggers.Where(trigger => trigger.Definition is not null).Select(trigger => CreateTrigger(trigger, name)),
            .. GetSpecificDatabaseObjects(SpecificDatabaseObjectTypeNames.Rule, table).Select(item => CreateRule(item, name)),
            .. GetSpecificDatabaseObjects(SpecificDatabaseObjectTypeNames.Policy, table).Select(item => CreatePolicy(item, name))
        ];
    }

    internal IList<TablePart> GetParts(IView view)
    {
        var name = SqlText.GetName(view);
        return
        [
            .. view.Indexes.Where(index => index.Definition is not null).Select(index => CreateIndex(index, view.SchemaName, name, false)),
            .. view.Triggers.Where(trigger => trigger.Definition is not null).Select(trigger => CreateTrigger(trigger, name)),
            .. GetSpecificDatabaseObjects(SpecificDatabaseObjectTypeNames.Rule, view).Select(item => CreateRule(item, name))
        ];
    }

    private IEnumerable<ISpecificDatabaseObject> GetSpecificDatabaseObjects(string type, object owner) =>
        structure.SpecificDatabaseObjects.Where(item => item.SpecificDatabaseObjectType == type).Where(item => item.Table == owner || item.View == owner);

    #region Constraints

    private static TablePart CreateConstraint(object source, string kind, string name, string ownerName, string text) => new()
    {
        Source = source,
        Kind = kind,
        Name = name,
        OwnerName = ownerName,
        ConstraintText = text,
        Creation = $"ALTER TABLE {ownerName} ADD CONSTRAINT {SqlText.Quote(name)} {text};",
        Deletion = $"ALTER TABLE {ownerName} DROP CONSTRAINT {SqlText.Quote(name)};"
    };

    private static TablePart CreatePrimaryKey(IPrimaryKey key, ITable table)
    {
        var part = CreateConstraint(key, "Primary key", key.Name ?? $"{table.Name}_pkey", SqlText.GetName(table), $"PRIMARY KEY {GetKeyColumns(key, key.Columns, table)}{GetCheckTime(key)}");
        part.KeyColumns = key.Columns.Select(column => column.Name).ToList();
        part.Risk = $"If a row has no value in these columns, or if two rows have the same values, {Refusal}";
        return part;
    }

    private static TablePart CreateUnique(IUniqueConstraint constraint, ITable table)
    {
        var nulls = SqlText.GetProperty(constraint, PropertyNames.EqualNulls) is null ? "" : "NULLS NOT DISTINCT ";
        var part = CreateConstraint(constraint, "Unique constraint", constraint.Name ?? "", SqlText.GetName(table),
            $"UNIQUE {nulls}{GetKeyColumns(constraint, constraint.Columns, table)}{GetCheckTime(constraint)}");
        part.KeyColumns = constraint.Columns.Select(column => column.Name).ToList();
        part.Risk = $"If two rows have the same values in these columns, {Refusal}";
        return part;
    }

    private static string GetKeyColumns(ISpecificDetails key, IList<IColumn> columns, ITable table)
    {
        var included = SqlText.FindColumns(SqlText.GetProperty(key, PropertyNames.IncludedColumns), table.Columns) ?? [];
        return $"({SqlText.Join(columns)}{(SqlText.GetProperty(key, PropertyNames.EndsWithPeriod) is null ? "" : " WITHOUT OVERLAPS")})"
            + (included.Count == 0 ? "" : $" INCLUDE ({SqlText.Join(included)})");
    }

    private static string GetCheckTime(ISpecificDetails constraint)
    {
        var value = SqlText.GetProperty(constraint, PropertyNames.CheckedLater);
        return value == PropertyNames.DeferredLater ? " DEFERRABLE INITIALLY DEFERRED" : value == PropertyNames.DeferrableOnDemand ? " DEFERRABLE" : "";
    }

    // A constraint that is not enforced never checks any row.
    private static string GetValidity(ISpecificDetails constraint) => SqlText.GetProperty(constraint, PropertyNames.Enabled) == "No" ? " NOT ENFORCED"
        : SqlText.GetProperty(constraint, PropertyNames.AllRowsChecked) == "No" ? " NOT VALID" : "";

    private static TablePart CreateCheck(ICheckConstraint constraint, string ownerName)
    {
        var validity = GetValidity(constraint);
        var part = CreateConstraint(constraint, "Check constraint", constraint.Name ?? "", ownerName,
            $"CHECK ({constraint.CheckClause}){(SqlText.GetProperty(constraint, PropertyNames.Inherited) is null ? "" : " NO INHERIT")}{validity}");
        part.Risk = validity.Length > 0 ? "As in the model, the existing rows are not checked." : $"If a row does not meet this condition, {Refusal}";
        return part;
    }

    private static TablePart CreateExclusion(ISpecificDatabaseObject source, string ownerName)
    {
        var part = CreateConstraint(source, "Exclusion constraint", source.Name, ownerName, SqlText.GetProperty(source, PropertyNames.Condition) ?? "");
        part.Risk = $"If two rows exclude each other, {Refusal}";
        return part;
    }

    private static TablePart CreateForeignKey(IForeignKey key, ITable table)
    {
        var period = SqlText.GetProperty(key, PropertyNames.EndsWithPeriod) is not null;
        var deleteColumns = SqlText.FindColumns(SqlText.GetProperty(key, PropertyNames.DeleteActionColumns), table.Columns) ?? [];
        var validity = GetValidity(key);
        var part = CreateConstraint(key, "Foreign key", key.Name!, SqlText.GetName(table),
            $"FOREIGN KEY ({GetColumns(key.ColumnPairs.Select(pair => pair.ReferencingColumn).ToList(), period)}) "
            + $"REFERENCES {SqlText.GetName(key.ReferencedTable)} ({GetColumns(key.ColumnPairs.Select(pair => pair.ReferencedColumn).ToList(), period)})"
            + (SqlText.GetProperty(key, PropertyNames.Match) is null ? "" : " MATCH FULL")
            + GetAction("DELETE", key.DeleteRule) + (deleteColumns.Count == 0 ? "" : $" ({SqlText.Join(deleteColumns)})")
            + GetAction("UPDATE", key.UpdateRule) + GetCheckTime(key) + validity);
        part.IsLate = true;
        part.Risk = validity.Length > 0 ? "As in the model, the existing rows are not checked." : $"If a row references nothing, {Refusal}";
        return part;
    }

    private static string GetColumns(IList<IColumn> columns, bool endsWithPeriod) =>
        endsWithPeriod ? $"{SqlText.Join(columns.SkipLast(1))}, PERIOD {SqlText.Quote(columns[^1].Name)}" : SqlText.Join(columns);

    private static string GetAction(string verb, ReferentialActionEnum? action) => action switch
    {
        ReferentialActionEnum.Restrict => $" ON {verb} RESTRICT",
        ReferentialActionEnum.Cascade => $" ON {verb} CASCADE",
        ReferentialActionEnum.SetNull => $" ON {verb} SET NULL",
        ReferentialActionEnum.SetDefault => $" ON {verb} SET DEFAULT",
        _ => ""
    };

    #endregion

    #region Indexes, triggers, rules and policies

    private static TablePart CreateIndex(IIndex index, string? schemaName, string ownerName, bool isPartitioned)
    {
        // For a partitioned table, PostgreSQL writes ONLY, which would create an index that nobody can use.
        var definition = index.Definition!;
        var position = isPartitioned ? SqlText.FindOutside(definition, " ON ONLY ") : -1;
        return new TablePart
        {
            Source = index,
            Kind = "Index",
            Name = index.Name,
            OwnerName = ownerName,
            Creation = SqlText.End(position < 0 ? definition : $"{definition[..position]} ON {definition[(position + " ON ONLY ".Length)..]}"),
            Deletion = $"DROP INDEX {SqlText.GetName(schemaName, index.Name)};",
            Risk = index.IsUnique ? $"If two rows have the same values in these columns, {Refusal}" : null,
            KeyColumns = index is { IsUnique: true, IsFiltered: false } && index.Columns.All(column => column.Column is not null) ? index.Columns.Select(column => column.Column!.Name).ToList() : []
        };
    }

    private static TablePart CreateTrigger(ITrigger trigger, string ownerName)
    {
        var part = CreateOwned(trigger, "Trigger", trigger.Name, ownerName, trigger.Definition!);
        SetState(part, trigger.IsEnabled);
        return part;
    }

    private static TablePart CreateRule(ISpecificDatabaseObject rule, string ownerName)
    {
        var part = CreateOwned(rule, "Rule", rule.Name, ownerName, rule.Definition ?? "");
        SetState(part, SqlText.GetProperty(rule, PropertyNames.Enabled) != "No");
        return part;
    }

    private static TablePart CreatePolicy(ISpecificDatabaseObject policy, string ownerName)
    {
        var roles = SqlText.GetProperty(policy, PropertyNames.Roles)?.Split(", ").Select(role => role == PropertyNames.EveryRole ? "PUBLIC" : SqlText.Quote(role)) ?? ["PUBLIC"];
        var statements = SqlText.GetProperty(policy, PropertyNames.Statements);
        var sql = $"CREATE POLICY {SqlText.Quote(policy.Name)} ON {ownerName}"
            + $" AS {(SqlText.GetProperty(policy, PropertyNames.SeveralPolicies) == PropertyNames.Restrictive ? "RESTRICTIVE" : "PERMISSIVE")}"
            + $" FOR {(statements == PropertyNames.AllStatements ? "ALL" : statements)} TO {string.Join(", ", roles)}"
            + (SqlText.GetProperty(policy, PropertyNames.VisibleRows) is { } visible ? $" USING ({visible})" : "")
            + (SqlText.GetProperty(policy, PropertyNames.AcceptedRows) is { } accepted ? $" WITH CHECK ({accepted})" : "");
        var part = CreateOwned(policy, "Policy", policy.Name, ownerName, sql);
        part.Risk = "A policy decides who sees and changes the rows. Check it, and check that its roles exist on this server.";
        return part;
    }

    private static TablePart CreateOwned(object source, string kind, string name, string ownerName, string sql) => new()
    {
        Source = source,
        Kind = kind,
        Name = name,
        OwnerName = ownerName,
        Creation = SqlText.End(sql),
        Deletion = $"DROP {kind.ToUpperInvariant()} {SqlText.Quote(name)} ON {ownerName};",
        IsLate = true
    };

    private static void SetState(TablePart part, bool isEnabled)
    {
        part.Enabling = GetState("ENABLE");
        part.Disabling = isEnabled ? null : GetState("DISABLE");

        string GetState(string verb) => $"ALTER TABLE {part.OwnerName} {verb} {part.Kind.ToUpperInvariant()} {SqlText.Quote(part.Name)};";
    }

    #endregion
}
