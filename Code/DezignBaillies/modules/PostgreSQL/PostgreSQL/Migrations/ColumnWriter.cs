using System.Text.RegularExpressions;
using DezignBaillies.Contracts.Structure;

namespace PostgreSQL.Migrations;

/// <summary>Writes the commands that add and change the columns of an existing table.</summary>
internal class ColumnWriter(MigrationPlan plan, RebuiltObjects rebuilt, ITable table)
{
    private string TableName { get; set; } = SqlText.GetName(table);

    internal IList<MigrationCommand> GetCommands()
    {
        var added = plan.GetNew<IColumn>(table).ToList();
        return
        [
            .. ProposeRenaming(added),
            .. added.Where(column => !column.IsComputed).SelectMany(Add),
            .. table.Columns.Where(column => !(column.IsComputed && plan.GetFinal(column).IsComputed)).SelectMany(column => Change(plan.GetFinal(column), column)),

            // After the columns that they use.
            .. added.Where(column => column.IsComputed).SelectMany(Add),
            .. table.Columns.Where(column => rebuilt.ComputedColumns.Contains(column) && !plan.IsInherited(table, column.Name)).Select(column =>
                MigrationCommand.Create($"Computed column {GetName(column)}. PostgreSQL puts it at the end of the table.", $"ALTER TABLE {TableName} ADD COLUMN {ColumnText.GetDefinition(plan.GetFinal(column))};"))
        ];
    }

    private string GetName(IColumn column) => $"{SqlText.Quote(column.Name)} of {TableName}";

    private string GetChange(IColumn column, string action) => $"ALTER TABLE {TableName} ALTER COLUMN {SqlText.Quote(column.Name)} {action};";

    #region New columns

    private IEnumerable<MigrationCommand> ProposeRenaming(IList<IColumn> added)
    {
        var removed = plan.GetRemoved<IColumn>().Where(change => change.Difference.ComparedOwner == table).Select(change => (IColumn)change.Compared!).ToList();
        return added.Where(column => !column.IsComputed).SelectMany(column => removed.Where(old => !old.IsComputed && TypeComparer.IsLossless(old.DataType, column.DataType))
            .Select(old => MigrationCommand.CreateInactive($"Perhaps the column {GetName(old)} was only renamed to {SqlText.Quote(column.Name)}. Then use this command, and delete the one that adds the column below.",
                $"ALTER TABLE {TableName} RENAME COLUMN {SqlText.Quote(old.Name)} TO {SqlText.Quote(column.Name)};")));
    }

    private IEnumerable<MigrationCommand> Add(IColumn column)
    {
        // PostgreSQL fills the existing rows itself with a default, a number or a calculation.
        var isRefused = !column.IsNullable && !column.IsComputed && !column.IsAutoIncrement && column.DefaultExpression is null;
        var model = MigrationPlan.GetTables(plan.Reference).FirstOrDefault(item => item.SchemaName == table.SchemaName && item.Name == table.Name)?.Columns ?? [];
        var isMoved = model.Skip(model.IndexOf(column) + 1).Any(next => table.Columns.Any(item => item.Name == next.Name));
        var definition = ColumnText.GetDefinition(column);
        var isSerial = ColumnText.IsSerial(column);
        if (isSerial && !plan.HasSequence(column))
            yield return MigrationCommand.Create($"Sequence of the new column {GetName(column)}", ColumnText.GetSequenceCreation(column));
        yield return MigrationCommand.Create($"New column {GetName(column)}{(isMoved ? ". PostgreSQL adds it at the end, so the order of the columns is not the one of the model" : "")}",
            $"ALTER TABLE {TableName} ADD COLUMN {definition};",
            isRefused ? new MigrationWarning("This column is required and has no default. If the table contains rows, PostgreSQL refuses it and nothing is changed. Use the commands below instead.") : null);
        if (isSerial)
            yield return MigrationCommand.Create($"The sequence belongs to the column {GetName(column)}", ColumnText.GetSequenceOwner(column, TableName));
        if (isRefused)
            yield return MigrationCommand.CreateInactive($"To fill the existing rows of the column {GetName(column)}, use this instead of the command above, with your own value",
                $"ALTER TABLE {TableName} ADD COLUMN {definition} DEFAULT <your value>;\n{GetChange(column, "DROP DEFAULT")}");
    }

    #endregion

    #region Existing columns

    private IEnumerable<MigrationCommand> Change(IColumn final, IColumn present)
    {
        if (plan.IsInherited(table, present.Name))
            yield break;

        var name = GetName(present);
        if (present.IsComputed && !final.IsComputed)
            yield return MigrationCommand.Create($"Column {name} is no longer computed. It keeps its present values.", GetChange(present, "DROP EXPRESSION"));
        if (ColumnText.IsIdentity(present) && !final.IsAutoIncrement)
            yield return MigrationCommand.Create($"Column {name} is no longer an auto-increment column. PostgreSQL also deletes its sequence.", GetChange(present, "DROP IDENTITY"),
                new MigrationWarning("The new rows need a value for this column. A program that does not give it can fail."));
        if (MigrationPlan.HasOtherType(final, present))
            yield return Convert(final, present, name);
        foreach (var command in ChangeNullability(final, present, name).Concat(ChangeAutoIncrement(final, present, name)).Concat(ChangeDefault(final, present, name)))
            yield return command;
    }

    private MigrationCommand Convert(IColumn final, IColumn present, string name)
    {
        var conversion = TypeComparer.GetConversion(present.Name, present.DataType, final.DataType);
        return MigrationCommand.Create($"Column {name}: {ColumnText.GetType(present)} becomes {ColumnText.GetType(final)}",
            GetChange(present, $"TYPE {ColumnText.GetType(final)}{conversion}"),
            TypeComparer.IsLossless(present.DataType, final.DataType) ? null
                : new MigrationWarning($"The type changes from {present.DataType} to {final.DataType}. Values can be rounded or changed, or PostgreSQL refuses one of them and nothing is changed. Check them before.", true),
            conversion.Length > 0 ? new MigrationWarning("PostgreSQL has no automatic conversion between these types. Check the one that this command uses.") : null,
            ColumnText.GetCollation(final) != ColumnText.GetCollation(present) ? new MigrationWarning("The collation changes, so the order of the texts can change too.") : null);
    }

    private IEnumerable<MigrationCommand> ChangeNullability(IColumn final, IColumn present, string name)
    {
        if (final.IsNullable == present.IsNullable)
            yield break;

        if (final.IsNullable)
        {
            yield return MigrationCommand.Create($"Column {name} accepts NULL", GetChange(present, "DROP NOT NULL"));
            yield break;
        }

        yield return MigrationCommand.CreateInactive($"To fill the empty values of the column {name}, with your own value",
            $"UPDATE {TableName} SET {SqlText.Quote(present.Name)} = <your value> WHERE {SqlText.Quote(present.Name)} IS NULL;");
        yield return MigrationCommand.Create($"Column {name} becomes required", GetChange(present, "SET NOT NULL"),
            new MigrationWarning("If a row contains NULL, PostgreSQL refuses it and nothing is changed. Fill these rows before."));
    }

    private IEnumerable<MigrationCommand> ChangeDefault(IColumn final, IColumn present, string name)
    {
        var old = present.IsComputed ? null : present.DefaultExpression;
        if (HasNewNumbering(final, present) || (old == final.DefaultExpression && !rebuilt.Defaults.Contains(present)))
            yield break;

        if (final.DefaultExpression is { } expression)
            yield return MigrationCommand.Create($"Default of the column {name}. The existing rows keep their values.", GetChange(present, $"SET DEFAULT {expression}"));
        else if (old is not null)
            yield return MigrationCommand.Create($"The column {name} has no default any more. It was: {old}", GetChange(present, "DROP DEFAULT"),
                final.IsNullable || final.IsAutoIncrement ? null : new MigrationWarning("The column is required. A program that does not give this value can fail."));
    }

    #endregion

    #region Auto-increment

    private static bool HasNewNumbering(IColumn final, IColumn present) => final.IsAutoIncrement
        && (ColumnText.IsIdentity(final) != ColumnText.IsIdentity(present) || !present.IsAutoIncrement || (ColumnText.IsSerial(final) && final.DefaultExpression != present.DefaultExpression));

    private IEnumerable<MigrationCommand> ChangeAutoIncrement(IColumn final, IColumn present, string name)
    {
        if (!final.IsAutoIncrement)
            yield break;

        if (HasNewNumbering(final, present))
        {
            yield return MigrationCommand.Create($"Column {name}: {GetKind(present)} becomes {GetKind(final)}. The numbers continue after the present ones.", GetNewNumbering(final, present));
            yield break;
        }

        // The sequence of a "serial" column does not follow the type of its column.
        if (ColumnText.IsSerial(final) && final.DataType != present.DataType && TypeComparer.IsInteger(final.DataType))
            yield return MigrationCommand.Create($"The sequence of the column {name} follows its new type", $"ALTER SEQUENCE {SqlText.FindSequence(final.DefaultExpression)} AS {final.DataType};");
        if (ColumnText.GetAutoIncrementKind(final) != ColumnText.GetAutoIncrementKind(present))
            yield return MigrationCommand.Create($"Column {name}: {GetKind(present)} becomes {GetKind(final)}", GetChange(present, $"SET {ColumnText.GetAutoIncrementKind(final)}"));
        if (ColumnText.GetStart(final) == ColumnText.GetStart(present) && ColumnText.GetStep(final) == ColumnText.GetStep(present))
            yield break;

        var description = $"Column {name}: start {ColumnText.GetStart(present)} and step {ColumnText.GetStep(present)} become {ColumnText.GetStart(final)} and {ColumnText.GetStep(final)}. The next number still follows the last one.";
        yield return MigrationCommand.Create(description, ColumnText.IsSerial(final) ? $"ALTER SEQUENCE {SqlText.FindSequence(final.DefaultExpression)} {ColumnText.GetNumbering(final)};"
            : GetChange(present, Regex.Replace(ColumnText.GetNumbering(final), "START|INCREMENT|MINVALUE|MAXVALUE", "SET $0")));
    }

    private static string GetKind(IColumn column) => ColumnText.GetAutoIncrementKind(column) ?? "no auto-increment";

    // PostgreSQL chose the name of the present sequence, so the script finds it. Its last number is kept.
    private string GetNewNumbering(IColumn final, IColumn present)
    {
        var lines = new List<string> { "DECLARE", "    last_number bigint;", "    was_used boolean := true;", $"    old_sequence text := pg_get_serial_sequence({SqlText.GetText(TableName)}, {SqlText.GetText(present.Name)});", "BEGIN" };
        if (present.IsAutoIncrement)
            lines.Add("    EXECUTE 'SELECT last_value, is_called FROM ' || old_sequence INTO last_number, was_used;");
        else
        {
            var (function, comparison) = ColumnText.GetStep(final) < 0 ? ("min", "<=") : ("max", ">=");
            var column = $"rows.{SqlText.Quote(present.Name)}";
            lines.Add($"    SELECT {function}({column}) INTO last_number FROM {TableName} AS rows WHERE {column} {comparison} {ColumnText.GetStart(final)};");
        }

        if (ColumnText.IsIdentity(present))
            lines.Add($"    {GetChange(present, "DROP IDENTITY")}");
        else if (present.DefaultExpression is not null)
            lines.Add($"    {GetChange(present, "DROP DEFAULT")}");
        if (ColumnText.IsSerial(present))
            lines.Add("    EXECUTE 'ALTER SEQUENCE ' || old_sequence || ' OWNED BY NONE';");
        if (ColumnText.IsSerial(final))
        {
            if (!plan.HasSequence(final))
                lines.Add($"    {ColumnText.GetSequenceCreation(final)}");
            lines.Add($"    {ColumnText.GetSequenceOwner(final, TableName)}");
            lines.Add($"    {GetChange(present, $"SET DEFAULT {final.DefaultExpression}")}");
        }
        else
            lines.Add($"    {GetChange(present, $"ADD {ColumnText.GetIdentity(final)}")}");
        lines.Add("    IF was_used AND last_number IS NOT NULL THEN");
        lines.Add($"        PERFORM setval(pg_get_serial_sequence({SqlText.GetText(TableName)}, {SqlText.GetText(present.Name)}), last_number);");
        lines.Add("    END IF;");
        lines.Add("END");
        return SqlText.GetBlock(string.Join('\n', lines));
    }

    #endregion
}
