using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Structure;

namespace SqlServer.Migrations;

/// <summary>Writes the tables, their columns, their keys, their constraints and their indexes.</summary>
internal class TableWriter(MigrationPlan plan, MigrationScript script)
{
    #region Removed for a moment

    internal void DeleteRebuiltParts()
    {
        foreach (var (table, key) in plan.ComparedTables.SelectMany(table => table.ForeignKeys.Select(key => (table, key))).Where(item => plan.Rebuilt.Contains(item.key)))
            script.Add($"Foreign key {SqlText.Quote(key.Name)} of {SqlText.GetName(table)}, created again below", GetConstraintDeletion(table, key.Name));

        foreach (var table in plan.ComparedTables)
        {
            // A clustered index is deleted last, because SQL Server builds the other ones again each time it changes.
            foreach (var index in table.Indexes.Where(plan.Rebuilt.Contains).OrderBy(TableText.IsClustered))
                script.Add($"Index {SqlText.Quote(index.Name)} of {SqlText.GetName(table)}, created again below", GetIndexDeletion(index, SqlText.GetName(table)));
            foreach (var constraint in table.CheckConstraints.Where(plan.Rebuilt.Contains))
                DeleteConstraint(table, "Check constraint", constraint.Name);
            foreach (var constraint in table.UniqueConstraints.Where(plan.Rebuilt.Contains))
                DeleteConstraint(table, "Unique constraint", constraint.Name);
            if (table.PrimaryKey is { } key && plan.Rebuilt.Contains(key))
                DeleteConstraint(table, "Primary key", key.Name);
        }

        // The rebuilt views are already deleted, and an altered view loses its indexes.
        foreach (var view in plan.Compared.Schemas.SelectMany(schema => schema.Views).Where(view => !plan.RebuiltModules.Contains(view)))
        {
            foreach (var index in view.Indexes.Where(plan.Rebuilt.Contains).OrderBy(TableText.IsClustered))
                script.Add($"Index {SqlText.Quote(index.Name)} of the view {SqlText.GetName(view.SchemaName, view.Name)}, created again below",
                    GetIndexDeletion(index, SqlText.GetName(view.SchemaName, view.Name)));
        }

        foreach (var table in plan.ComparedTables)
        {
            foreach (var column in table.Columns.Where(column => column.IsComputed && plan.TouchedColumns.Contains(column)))
                script.Add($"Computed column {SqlText.Quote(column.Name)} of {SqlText.GetName(table)}, created again below", GetColumnDeletion(table, column));
        }
    }

    private void DeleteConstraint(ITable table, string kind, string? name) =>
        script.Add($"{kind} {SqlText.Quote(name ?? "")} of {SqlText.GetName(table)}, created again below", GetConstraintDeletion(table, name));

    private static string GetConstraintDeletion(ITable table, string? name) => $"ALTER TABLE {SqlText.GetName(table)} DROP CONSTRAINT {SqlText.Quote(name ?? "")};";

    private static string GetIndexDeletion(IIndex index, string ownerName) => $"DROP INDEX {SqlText.Quote(index.Name)} ON {ownerName};";

    private static string GetColumnDeletion(ITable table, IColumn column) => $"ALTER TABLE {SqlText.GetName(table)} DROP COLUMN {SqlText.Quote(column.Name)};";

    // The analysis does not read the name of a default, so the script finds it.
    private static string GetDefaultDeletion(ITable table, IColumn column) => $"""
        DECLARE @command nvarchar(max) = (SELECT {SqlText.GetText($"ALTER TABLE {SqlText.GetName(table)} DROP CONSTRAINT ")} + QUOTENAME(name) FROM sys.default_constraints
            WHERE parent_object_id = OBJECT_ID({SqlText.GetText(SqlText.GetName(table))})
                AND parent_column_id = COLUMNPROPERTY(parent_object_id, {SqlText.GetText(column.Name)}, 'ColumnId'));
        EXEC (@command);
        """;

    #endregion

    #region New tables

    internal void CreateTables()
    {
        foreach (var table in plan.GetNew<ITable>())
        {
            var owner = FindHistoryOwner(table);
            if (owner is null)
                CreateTable(table);
            else if (plan.GetNew<ITable>().Contains(owner))
                script.AddOmission($"Table {SqlText.GetName(table)}: SQL Server creates it with {SqlText.GetName(owner)}, whose history it keeps. Its own indexes can be different.");
            else
                script.AddOmission($"Table {SqlText.GetName(table)} keeps the history of {SqlText.GetName(owner)}. The script does not start or stop the history of an existing table.");
        }
    }

    /// <summary>Writes one table alone, as it is.</summary>
    internal void WriteCreation(ITable table)
    {
        CreateTable(table);
        foreach (var key in table.ForeignKeys)
            CreateForeignKey(table, key, false);
        foreach (var trigger in table.Triggers)
            script.AddOmission($"Trigger {SqlText.Quote(trigger.Name)} of {SqlText.GetName(table)}: this script only creates the table.");
    }

    // The table whose history is in this one.
    private ITable? FindHistoryOwner(ITable table) => plan.Reference.Schemas.SelectMany(schema => schema.Tables).FirstOrDefault(item =>
        table.CreatedFor == $"{item.SchemaName}.{item.Name}" || SqlText.GetProperty(item, PropertyNames.HistoryTable) == $"{table.SchemaName}.{table.Name}");

    private void CreateTable(ITable table)
    {
        var name = SqlText.GetName(table);
        var period = SqlText.GetProperty(table, PropertyNames.PeriodColumns) is { } text ? SqlText.FindColumns(text, table.Columns) : null;
        var lines = new List<string>();
        foreach (var column in table.Columns.Where(column => IsReadable(table, column)))
            lines.Add(plan.Text.GetDefinition(column, period?.IndexOf(column) switch { 0 => "START", 1 => "END", _ => null }));
        if (table.PrimaryKey is { } key)
            lines.Add($"{TableText.GetNamePart(key.Name, key.IsNameGenerated)}{TableText.GetKey(key)}");
        foreach (var constraint in table.UniqueConstraints)
            lines.Add($"{TableText.GetNamePart(constraint.Name, constraint.IsNameGenerated)}{TableText.GetKey(constraint)}");
        foreach (var constraint in table.CheckConstraints.Where(IsSimple))
            lines.Add($"{TableText.GetNamePart(constraint.Name, constraint.IsNameGenerated)}{TableText.GetCheck(constraint)}");
        if (period is { Count: 2 })
            lines.Add($"PERIOD FOR SYSTEM_TIME ({SqlText.Join(period)})");

        script.Add($"Table {name}", $"""
            CREATE TABLE {name}
            (
                {string.Join($",{Environment.NewLine}    ", lines)}
            ){GetHistory(table)};
            """);
        foreach (var constraint in table.CheckConstraints.Where(constraint => !IsSimple(constraint)))
            CreateCheck(table, constraint, false);
        foreach (var index in table.Indexes.OrderByDescending(TableText.IsClustered))
            CreateIndex(index, name, table.Columns, false);
    }

    private static bool IsSimple(ICheckConstraint constraint) => constraint.Expression is not null && TableText.IsEnabled(constraint) && TableText.IsChecked(constraint);

    private string GetHistory(ITable table)
    {
        var history = plan.Reference.Schemas.SelectMany(schema => schema.Tables).FirstOrDefault(item => SqlText.GetProperty(table, PropertyNames.HistoryTable) == $"{item.SchemaName}.{item.Name}");
        return SqlText.GetProperty(table, PropertyNames.HistoryTable) is null ? ""
            : $" WITH (SYSTEM_VERSIONING = ON{(history is null ? "" : $" (HISTORY_TABLE = {SqlText.GetName(history)})")})";
    }

    private bool IsReadable(ITable table, IColumn column)
    {
        var fullName = $"{SqlText.Quote(column.Name)} of {SqlText.GetName(table)}";
        if (TableText.HasBoundDefault(column))
            script.AddOmission($"Column {fullName}: its default is a separate object, a deprecated feature. The column is created without default.");
        if (!column.IsComputed || column.ComputedExpression is not null)
            return true;

        script.AddOmission($"Column {fullName} is computed, but its calculation was not read.");
        return false;
    }

    #endregion

    #region Columns

    internal void ChangeColumns()
    {
        foreach (var table in plan.ComparedTables)
        {
            ProposeRenaming(table);
            foreach (var column in plan.GetNew<IColumn>(table).Where(column => !column.IsComputed))
                AddColumn(table, column);
            foreach (var column in table.Columns.Where(column => !column.IsComputed && plan.IsChosen(column)))
                ChangeColumn(table, plan.GetFinal(column), column);

            // After the columns that they use.
            foreach (var column in plan.GetNew<IColumn>(table).Where(column => column.IsComputed))
                AddColumn(table, column);
            foreach (var column in table.Columns.Where(column => column.IsComputed))
                ChangeComputedColumn(table, plan.GetFinal(column), column);
        }

        foreach (var difference in plan.Differences.Where(difference => difference is { State: DifferenceEnum.Different, ComparedObject: ITable }))
        {
            var table = (ITable)difference.ComparedObject!;
            foreach (var (name, wanted, present) in difference.Properties.Where(property => property.State == PropertyStateEnum.Different).Select(property => DifferenceText.GetTableProperty(property, difference)))
                script.AddOmission($"Table {SqlText.GetName(table)}: {name} ({present ?? "none"} here, {wanted ?? "none"} in the model). "
                    + "SQL Server cannot change it without another table, or it needs a decision that the script does not take.");
        }
    }

    private void ProposeRenaming(ITable table)
    {
        var removed = plan.GetRemoved<IColumn>().Where(difference => difference.ComparedOwner == table).Select(difference => (IColumn)difference.ComparedObject!).ToList();
        foreach (var column in plan.GetNew<IColumn>(table).Where(column => !column.IsComputed))
        {
            foreach (var old in removed.Where(old => !old.IsComputed && TypeComparer.IsLossless(old.DataType, column.DataType)))
                script.AddInactive($"Perhaps the column {SqlText.Quote(old.Name)} of {SqlText.GetName(table)} was only renamed to {SqlText.Quote(column.Name)}. "
                    + "Then use this command, and delete the one that adds the column below.",
                    $"EXEC sys.sp_rename {SqlText.GetText($"{SqlText.GetName(table)}.{SqlText.Quote(old.Name)}")}, {SqlText.GetText(column.Name)}, 'COLUMN';");
        }
    }

    private void AddColumn(ITable table, IColumn column)
    {
        var name = $"{SqlText.Quote(column.Name)} of {SqlText.GetName(table)}";
        if (MigrationPlan.IsHistory(table, plan.Compared))
        {
            script.AddOmission($"Column {name}: SQL Server adds it with the one of the table whose history is here.");
            return;
        }
        if (!IsReadable(table, column))
            return;

        // SQL Server fills the existing rows itself with a default, a number or a row version.
        var isRefused = !column.IsNullable && !column.IsComputed && !column.IsAutoIncrement && !TableText.HasOwnDefault(column) && column.DataType is not ("timestamp" or "rowversion");
        var model = plan.GetReferenceColumns(table);
        var isMoved = model.Skip(model.IndexOf(column) + 1).Any(next => table.Columns.Any(item => SqlText.AreSame(item.Name, next.Name)));
        script.Add($"New column {name}{(isMoved ? ". SQL Server adds it at the end, so the order of the columns is not the one of the model" : "")}", $"ALTER TABLE {SqlText.GetName(table)} ADD {plan.Text.GetDefinition(column)};",
            isRefused ? new MigrationWarning("This column is required and has no default. If the table contains rows, SQL Server refuses it and the script stops. Use the commands below instead.") : null);
        if (isRefused)
            script.AddInactive($"To fill the existing rows of the column {name}, use this instead of the command above, with your own value",
                $"ALTER TABLE {SqlText.GetName(table)} ADD {plan.Text.GetDefinition(column)} CONSTRAINT [DF_Temporary] DEFAULT (<your value>);\n"
                + $"ALTER TABLE {SqlText.GetName(table)} DROP CONSTRAINT [DF_Temporary];");
    }

    private void ChangeColumn(ITable table, IColumn reference, IColumn compared)
    {
        var name = $"{SqlText.Quote(compared.Name)} of {SqlText.GetName(table)}";
        var change = plan.GetChange(reference, compared, table);
        if (change == ColumnChangeEnum.Impossible)
        {
            script.AddOmission($"Column {name}: {GetImpossibleReason(table, reference, compared)}");
            return;
        }

        if (GetAutoIncrementRule(reference) != GetAutoIncrementRule(compared))
            script.AddOmission($"Column {name}: the start or the step of its auto-increment is different. SQL Server cannot change it without another column.");
        if (new[] { reference, compared }.Any(TableText.HasBoundDefault) && reference.DefaultExpression != compared.DefaultExpression)
            script.AddOmission($"Column {name}: one of the defaults is a separate object, a deprecated feature. The script does not change it.");

        // A default prevents SQL Server from changing the type, but not the length.
        var isTypeChanged = change == ColumnChangeEnum.Alter && (TypeComparer.GetBaseName(plan.Text.GetDataType(reference)) != TypeComparer.GetBaseName(plan.Text.GetDataType(compared))
            || SqlText.GetProperty(reference, PropertyNames.Collation) != SqlText.GetProperty(compared, PropertyNames.Collation));
        var hasOtherDefault = reference.DefaultExpression != compared.DefaultExpression;
        var isDefaultMoved = (hasOtherDefault || isTypeChanged) && !TableText.HasBoundDefault(reference) && !TableText.HasBoundDefault(compared);
        if (isDefaultMoved && compared.DefaultExpression is not null)
            script.Add($"Remove the present default of the column {name}: {compared.DefaultExpression}", GetDefaultDeletion(table, compared),
                reference.DefaultExpression is null ? new MigrationWarning("The model has no default for this column. A program that does not give this value can fail.") : null);
        if (change == ColumnChangeEnum.Alter)
            AlterColumn(table, reference, compared, name);
        if (isDefaultMoved && reference.DefaultExpression is not null)
            script.Add($"Default of the column {name}. The existing rows keep their values.",
                $"ALTER TABLE {SqlText.GetName(table)} ADD DEFAULT ({reference.DefaultExpression}) FOR {SqlText.Quote(compared.Name)};");
    }

    private void AlterColumn(ITable table, IColumn reference, IColumn compared, string name)
    {
        var warnings = new List<MigrationWarning?>();
        if (!TypeComparer.IsLossless(compared.DataType, reference.DataType))
            warnings.Add(new($"The type changes from {compared.DataType} to {reference.DataType}. Values can be cut, rounded or refused. Check them before.", true));
        if (SqlText.GetProperty(reference, PropertyNames.Collation) != SqlText.GetProperty(compared, PropertyNames.Collation))
            warnings.Add(new("The collation changes. Some characters can be replaced, and texts that were different can become equal.", true));
        var becomesRequired = compared.IsNullable && !reference.IsNullable;
        if (becomesRequired)
            warnings.Add(new("The column becomes required. If a row contains NULL, SQL Server refuses it and the script stops. Fill these rows before."));
        if (becomesRequired)
            script.AddInactive($"To fill the empty values of the column {name}, with your own value",
                $"UPDATE {SqlText.GetName(table)} SET {SqlText.Quote(compared.Name)} = <your value> WHERE {SqlText.Quote(compared.Name)} IS NULL;");
        script.Add($"Column {name}: {compared.DataType}, {GetRule(compared)}, becomes {reference.DataType}, {GetRule(reference)}",
            $"ALTER TABLE {SqlText.GetName(table)} ALTER COLUMN {SqlText.Quote(compared.Name)} {plan.Text.GetTypeAndRule(reference)};", warnings);
    }

    private static string GetRule(IColumn column) => column.IsNullable ? "accepts NULL" : "required";

    private static string GetAutoIncrementRule(IColumn column) =>
        $"{SqlText.GetProperty(column, PropertyNames.AutoIncrementStart)} {SqlText.GetProperty(column, PropertyNames.AutoIncrementStep)}";

    private string GetImpossibleReason(ITable table, IColumn reference, IColumn compared)
    {
        if (MigrationPlan.IsHistory(table, plan.Compared))
            return "SQL Server changes it with the one of the table whose history is here.";
        if (plan.BlockedColumns.Contains(compared))
        {
            var keys = plan.GetForeignKeyNames(compared);
            return keys.Count == 0 ? "it is in an index that the script cannot create again."
                : $"its type changes from {compared.DataType} to {reference.DataType}, but at least one column that a foreign key links to it cannot change: "
                    + $"{string.Join(", ", keys.Select(SqlText.Quote))}. All these columns must change together.";
        }
        if (reference.IsAutoIncrement != compared.IsAutoIncrement)
            return $"it {(reference.IsAutoIncrement ? "becomes" : "is no longer")} an auto-increment column. SQL Server cannot change that: the table must be created again and its rows copied.";
        if (reference.IsComputed != compared.IsComputed)
            return reference.IsComputed ? "it becomes a computed column. The present values would be lost, so the script does not replace it."
                : "it is no longer computed. The column must be created again, then filled.";
        return reference.IsComputed ? "its new calculation was not read." : "SQL Server cannot change a row version column.";
    }

    private void ChangeComputedColumn(ITable table, IColumn reference, IColumn compared)
    {
        var name = $"{SqlText.Quote(compared.Name)} of {SqlText.GetName(table)}";
        var change = plan.GetChange(reference, compared, table);
        var isRebuilt = plan.TouchedColumns.Contains(compared);

        // The column was deleted when another one that it uses changes, so it always comes back.
        if (isRebuilt)
            script.Add($"Computed column {name}. SQL Server puts it at the end of the table.",
                $"ALTER TABLE {SqlText.GetName(table)} ADD {plan.Text.GetDefinition(change == ColumnChangeEnum.Impossible ? compared : reference)};");
        if (plan.IsChosen(compared) && change == ColumnChangeEnum.Impossible)
            script.AddOmission($"Column {name}: {GetImpossibleReason(table, reference, compared)}");
        else if (plan.IsChosen(compared) && !isRebuilt)
            script.AddOmission($"Column {name}: its calculation is the same. Its type follows the columns that it uses.");
    }

    #endregion

    #region Keys, constraints and indexes

    internal void CreateParts()
    {
        foreach (var table in plan.ComparedTables)
        {
            var name = SqlText.GetName(table);
            var columns = plan.GetReferenceColumns(table);
            var parts = new List<(ISpecificDetails Part, Action<string?> Write)>();
            // The present ones come first, so a new clustered index never takes their place.
            if (table.PrimaryKey is { } present)
                AddChanged(present, "Primary key", item => item.Name, item => item.IsNameGenerated, TableText.GetKey);
            foreach (var constraint in table.UniqueConstraints)
                AddChanged(constraint, "Unique constraint", item => item.Name, item => item.IsNameGenerated, TableText.GetKey);
            foreach (var index in table.Indexes.Where(plan.Rebuilt.Contains))
                parts.Add((plan.GetFinal(index), other => CreateIndex(plan.GetFinal(index), name, plan.IsChosen(index) ? columns : table.Columns, plan.IsChosen(index), other)));
            foreach (var key in plan.GetNew<IPrimaryKey>(table))
                parts.Add((key, other => CreateKey(table, "Primary key", key.Name, key.IsNameGenerated, TableText.GetKey(key, other is null), true, other)));
            foreach (var constraint in plan.GetNew<IUniqueConstraint>(table))
                parts.Add((constraint, other => CreateKey(table, "Unique constraint", constraint.Name, constraint.IsNameGenerated, TableText.GetKey(constraint, other is null), true, other)));
            foreach (var index in plan.GetNew<IIndex>(table))
                parts.Add((index, other => CreateIndex(index, name, columns, true, other)));

            // The other indexes of a table are built on its clustered one, and there is only one.
            var clusteredName = FindClusteredName(table);
            foreach (var (part, write) in parts.OrderByDescending(item => TableText.IsClustered(item.Part)))
            {
                write(TableText.IsClustered(part) ? clusteredName : null);
                if (TableText.IsClustered(part))
                    clusteredName ??= "the one above";
            }
            CreateChecks(table);

            void AddChanged<T>(T compared, string kind, Func<T, string?> getName, Func<T, bool?> isGenerated, Func<T, bool, string> getKey) where T : class, ISpecificDetails
            {
                var final = plan.GetFinal(compared);
                if (plan.Rebuilt.Contains(compared))
                    parts.Add((final, other => CreateKey(table, kind, getName(final), isGenerated(final), getKey(final, other is null), getKey(final, true) != getKey(compared, true), other)));
                else if (plan.IsChosen(compared))
                    RenameConstraint(table, kind, getName(compared), getName(final), isGenerated(final));
            }
        }
    }

    // The present clustered index, when the script does not delete it.
    private string? FindClusteredName(ITable table)
    {
        var names = table.Indexes.Select(index => (Part: (ISpecificDetails)index, Name: (string?)index.Name))
            .Concat(table.UniqueConstraints.Select(constraint => (Part: (ISpecificDetails)constraint, Name: constraint.Name)))
            .Concat(table.PrimaryKey is { } key ? [(Part: (ISpecificDetails)key, Name: key.Name)] : []);
        return names.Where(item => TableText.IsClustered(item.Part) && !plan.Rebuilt.Contains(item.Part)).Select(item => SqlText.Quote(item.Name ?? "")).FirstOrDefault();
    }

    private static MigrationWarning? GetClusteredWarning(string? otherName) => otherName is null ? null
        : new($"It is clustered in the model, but a table has only one clustered index and this one already has {otherName}. It is therefore not clustered here.");

    /// <param name="otherName">Another clustered index that takes the place of this one, or null.</param>
    private void CreateKey(ITable table, string kind, string? name, bool? isGenerated, string definition, bool isNew, string? otherName) =>
        script.Add(GetDescription(kind, name, isGenerated, table), $"ALTER TABLE {SqlText.GetName(table)} ADD {TableText.GetNamePart(name, isGenerated)}{definition};",
            isNew ? new MigrationWarning("If two rows have the same values in these columns, SQL Server refuses it and the script stops.") : null, GetClusteredWarning(otherName));

    private static string GetDescription(string kind, string? name, bool? isGenerated, ITable table) =>
        $"{kind} {(name is null || isGenerated == true ? "" : $"{SqlText.Quote(name)} ")}of {SqlText.GetName(table)}";

    private void RenameConstraint(ITable table, string kind, string? oldName, string? newName, bool? isGenerated)
    {
        if (newName is null || oldName is null || isGenerated == true)
            script.AddOmission($"{kind} {SqlText.Quote(oldName ?? "")} of {SqlText.GetName(table)} is the same, but the database chose its name in the model. It keeps its name here.");
        else
            script.Add($"New name of the {kind.ToLowerInvariant()} of {SqlText.GetName(table)}",
                $"EXEC sys.sp_rename {SqlText.GetText(SqlText.GetName(table.SchemaName, oldName))}, {SqlText.GetText(newName)}, 'OBJECT';");
    }

    /// <param name="hasRows">The index is new and its table can already contain rows.</param>
    /// <param name="otherName">Another clustered index that takes the place of this one, or null.</param>
    internal void CreateIndex(IIndex index, string ownerName, IList<IColumn> columns, bool hasRows, string? otherName = null)
    {
        var description = $"Index {SqlText.Quote(index.Name)} of {ownerName}";
        if (TableText.GetIndex(index, ownerName, columns, otherName is null) is not { } sql)
        {
            script.AddOmission($"{description}: the script cannot create this index here ({SqlText.GetProperty(index, PropertyNames.IndexKind)}).");
            return;
        }

        script.Add(description, sql, index.IsUnique && hasRows
            ? new MigrationWarning("If two rows have the same values in these columns, SQL Server refuses it and the script stops.") : null, GetClusteredWarning(otherName));
        if (!TableText.IsEnabled(index))
            script.Add($"{description} is disabled in the model", $"ALTER INDEX {SqlText.Quote(index.Name)} ON {ownerName} DISABLE;");
    }

    private void CreateChecks(ITable table)
    {
        foreach (var constraint in plan.GetNew<ICheckConstraint>(table))
            CreateCheck(table, constraint, true);
        foreach (var constraint in table.CheckConstraints)
        {
            var final = plan.GetFinal(constraint);
            if (plan.Rebuilt.Contains(constraint))
                CreateCheck(table, final, TableText.GetCheck(final) != TableText.GetCheck(constraint));
            else if (plan.IsChosen(constraint))
                RenameConstraint(table, "Check constraint", constraint.Name, final.Name, final.IsNameGenerated);
        }
    }

    private void CreateCheck(ITable table, ICheckConstraint constraint, bool isNew)
    {
        var description = GetDescription("Check constraint", constraint.Name, constraint.IsNameGenerated, table);
        if (constraint.Expression is null)
        {
            script.AddOmission($"{description}: its condition was not read.");
            return;
        }

        AddCheckedConstraint(description, table, constraint.Name, constraint.IsNameGenerated, TableText.GetCheck(constraint), constraint,
            isNew ? "If a row does not meet this condition, SQL Server refuses it and the script stops." : null);
    }

    private void AddCheckedConstraint(string description, ITable table, string? name, bool? isGenerated, string definition, ISpecificDetails source, string? risk)
    {
        var isChecked = TableText.IsChecked(source);
        var sql = $"ALTER TABLE {SqlText.GetName(table)} WITH {(isChecked ? "CHECK" : "NOCHECK")} ADD {TableText.GetNamePart(name, isGenerated)}{definition};";
        script.Add(description, sql, !isChecked ? new MigrationWarning("As in the model, the existing rows are not checked.") : risk is null ? null : new MigrationWarning(risk));
        if (TableText.IsEnabled(source))
            return;
        if (name is null || isGenerated == true)
            script.AddOmission($"{description} is disabled in the model. SQL Server chooses its name here, so the script cannot disable it.");
        else
            script.Add($"{description} is disabled in the model", $"ALTER TABLE {SqlText.GetName(table)} NOCHECK CONSTRAINT {SqlText.Quote(name)};");
    }

    internal void CreateForeignKeys()
    {
        foreach (var (table, key) in plan.GetNew<ITable>().Where(table => FindHistoryOwner(table) is null).SelectMany(table => table.ForeignKeys.Select(key => (table, key))))
            CreateForeignKey(table, key, false);
        foreach (var table in plan.ComparedTables)
        {
            foreach (var key in plan.GetNew<IForeignKey>(table))
                CreateForeignKey(table, key, true);
            foreach (var key in table.ForeignKeys)
            {
                var final = plan.GetFinal(key);
                if (plan.Rebuilt.Contains(key))
                    CreateForeignKey(table, final, TableText.GetForeignKey(final) != TableText.GetForeignKey(key));
                else if (plan.IsChosen(key))
                    RenameConstraint(table, "Foreign key", key.Name, final.Name, final.IsNameGenerated);
            }
        }
    }

    private void CreateForeignKey(ITable table, IForeignKey key, bool isNew)
    {
        // The other foreign keys are differences of their own, so the plan already refused them.
        var description = $"{GetDescription("Foreign key", key.Name, key.IsNameGenerated, table)} to {SqlText.GetName(key.ReferencedTable)}";
        if (plan.GetMissingColumns(table, key) is { Count: > 0 } missing)
            script.AddOmission($"{description}: It needs what is missing and was not chosen: {string.Join(", ", missing)}.");
        else if (plan.HasOtherTypes(table, key))
            script.AddOmission($"{description}: the two columns that it links would not have the same type. Their changes must be chosen too, and be possible.");
        else
            AddCheckedConstraint(description, table, key.Name, key.IsNameGenerated, TableText.GetForeignKey(key), key,
                isNew ? "If a row references nothing, SQL Server refuses it and the script stops." : null);
    }

    #endregion

    #region Deletions

    internal void WriteDeletions()
    {
        foreach (var difference in plan.GetRemoved<IForeignKey>())
            DeleteLater(difference, difference.Name);
        foreach (var difference in plan.GetRemoved<IIndex>())
            script.AddInactive($"Delete the index {SqlText.Quote(difference.Name)} of {GetOwnerName(difference)}", GetIndexDeletion((IIndex)difference.ComparedObject!, GetOwnerName(difference)));
        foreach (var difference in plan.GetRemoved<ICheckConstraint>())
            DeleteLater(difference, ((ICheckConstraint)difference.ComparedObject!).Name);
        foreach (var difference in plan.GetRemoved<IUniqueConstraint>())
            DeleteLater(difference, ((IUniqueConstraint)difference.ComparedObject!).Name);
        foreach (var difference in plan.GetRemoved<IPrimaryKey>())
            DeleteLater(difference, ((IPrimaryKey)difference.ComparedObject!).Name);
        foreach (var difference in plan.GetRemoved<IColumn>())
            DeleteColumn((ITable)difference.ComparedOwner!, (IColumn)difference.ComparedObject!);
        foreach (var difference in plan.GetRemoved<ITable>())
            DeleteTable((ITable)difference.ComparedObject!);
    }

    private static string GetOwnerName(IDifference difference) => SqlText.GetName(difference.SchemaName, difference.OwnerName ?? "");

    private void DeleteLater(IDifference difference, string? name) =>
        script.AddInactive($"Delete the {DifferenceText.GetObjectType(difference).ToLowerInvariant()} {SqlText.Quote(name ?? "")} of {GetOwnerName(difference)}", GetConstraintDeletion((ITable)difference.ComparedOwner!, name));

    private void DeleteColumn(ITable table, IColumn column)
    {
        var name = $"{SqlText.Quote(column.Name)} of {SqlText.GetName(table)}";
        if (MigrationPlan.IsHistory(table, plan.Compared))
        {
            script.AddOmission($"Column {name}: SQL Server deletes it with the one of the table whose history is here.");
            return;
        }

        var users = GetUsers(table, column);
        script.AddInactive($"Delete the column {name}{(users.Count == 0 ? "" : $". First delete what uses it: {string.Join(", ", users)}")}",
            $"{(TableText.HasOwnDefault(column) ? $"{GetDefaultDeletion(table, column)}\n" : "")}{GetColumnDeletion(table, column)}",
            column.IsComputed ? null : new MigrationWarning("All the values of this column are lost.", true));
    }

    private IList<string> GetUsers(ITable table, IColumn column)
    {
        var names = table.Indexes.Where(index => index.Columns.Any(item => item.Column == column) || TableText.GetIncludedColumns(index, table.Columns)?.Contains(column) == true
                || SqlText.Uses(index.FilterExpression, column.Name)).Select(index => index.Name)
            .Concat(table.UniqueConstraints.Where(item => item.Columns.Contains(column)).Select(item => item.Name))
            .Concat(table.CheckConstraints.Where(item => SqlText.Uses(item.Expression, column.Name)).Select(item => item.Name))
            .Concat(table.Columns.Where(item => item.IsComputed && SqlText.Uses(item.ComputedExpression, column.Name)).Select(item => item.Name))
            .Concat(plan.ComparedTables.SelectMany(item => item.ForeignKeys).Where(key => key.ColumnPairs.Any(pair => pair.SourceColumn == column || pair.ReferencedColumn == column)).Select(key => key.Name))
            .Append(table.PrimaryKey?.Columns.Contains(column) == true ? table.PrimaryKey.Name : null);
        return names.OfType<string>().Distinct().Select(SqlText.Quote).ToList();
    }

    private void DeleteTable(ITable table)
    {
        var name = SqlText.GetName(table);
        if (MigrationPlan.IsHistory(table, plan.Compared))
        {
            script.AddOmission($"Table {name} keeps the history of another table. The script does not stop the history of an existing table.");
            return;
        }

        var keys = plan.ComparedTables.Where(item => item != table).SelectMany(item => item.ForeignKeys).Where(key => key.ReferencedTable == table).Select(key => SqlText.Quote(key.Name)).ToList();
        var hasHistory = SqlText.GetProperty(table, PropertyNames.HistoryTable) is not null;
        script.AddInactive($"Delete the table {name}{(keys.Count == 0 ? "" : $". First delete the foreign keys that reference it: {string.Join(", ", keys)}")}",
            $"{(hasHistory ? $"ALTER TABLE {name} SET (SYSTEM_VERSIONING = OFF);\n" : "")}DROP TABLE {name};",
            new MigrationWarning($"All the rows of this table are lost.{(hasHistory ? " The table that keeps its history stays." : "")}", true));
    }

    #endregion
}
