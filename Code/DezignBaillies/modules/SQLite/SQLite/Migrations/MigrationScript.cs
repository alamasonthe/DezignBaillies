using System.Text;

namespace SQLite.Migrations;

/// <summary>
/// Collects the commands and writes the whole script. SQLite has no way to stop a script, and some tools continue after an error. So each step proves
/// its result in a temporary table, and the last command keeps the changes only when all the proofs are there.
/// </summary>
internal class MigrationScript
{
    private StringBuilder Body { get; set; } = new();
    private IList<string> DataWarnings { get; set; } = [];
    private IList<string> Warnings { get; set; } = [];
    private IList<string> Omissions { get; set; } = [];
    private string? PendingSection { get; set; }
    private int CheckCount { get; set; }

    private static string ViolationName { get; set; } = "Broken foreign keys before the changes";

    /// <summary>False when SQLite cannot look for the rows that reference nothing.</summary>
    internal bool CanCheckForeignKeys { get; set; } = true;

    /// <summary>The title is written only when the section is not empty.</summary>
    internal void StartSection(string title) => PendingSection = title;

    internal void Add(string description, IList<MigrationCommand> commands, params IList<MigrationWarning?> warnings) => AddWithDetails(description, [], commands, warnings);

    /// <param name="details">More lines under the description. The lists at the start of the script do not repeat them.</param>
    internal void AddWithDetails(string description, IList<string> details, IList<MigrationCommand> commands, IList<MigrationWarning?> warnings)
    {
        WriteDescription(description, warnings, details);
        CheckCount += commands.Count(command => command.CheckDescription is not null);
        Body.AppendLine(GetText(commands, "command")).AppendLine();
    }

    /// <summary>Writes commands that do nothing until the user removes the comment marks.</summary>
    internal void AddInactive(string description, IList<MigrationCommand> commands, params IList<MigrationWarning?> warnings)
    {
        WriteDescription(description, warnings);
        Body.AppendLine(SqlText.GetComment(GetText(commands, "deletion"))).AppendLine();
    }

    /// <summary>Something that the script does not do.</summary>
    internal void AddOmission(string text)
    {
        Omissions.Add(SqlText.GetLine(text));
        WriteDescription($"NOT DONE: {text}", []);
        Body.AppendLine();
    }

    /// <summary>Compares the database with its analysis, before the first change.</summary>
    internal void AddAnalysisCheck(MigrationCommand check)
    {
        WriteSection();
        CheckCount++;
        Body.AppendLine(GetCheck(check, "analysis")).AppendLine();
    }

    private static string GetText(IList<MigrationCommand> commands, string kind) => string.Join(Environment.NewLine,
        commands.Select(command => command.CheckDescription is null ? $"SAVEPOINT step;{Environment.NewLine}{command.Sql}" : GetCheck(command, kind)));

    private static string GetCheck(MigrationCommand check, string kind) =>
        $"INSERT INTO temp.migration_checks SELECT {SqlText.GetText(kind)}, {SqlText.GetText(SqlText.GetLine(check.CheckDescription!))},{Environment.NewLine}    {check.Sql},{Environment.NewLine}    {check.Expected};";

    private void WriteSection()
    {
        if (PendingSection is not { } section)
            return;
        var line = new string('=', 100);
        Body.AppendLine($"-- {line}").AppendLine($"-- {section}").AppendLine($"-- {line}").AppendLine();
        PendingSection = null;
    }

    private void WriteDescription(string description, IEnumerable<MigrationWarning?> warnings, params IList<string> details)
    {
        WriteSection();
        Body.AppendLine($"-- {SqlText.GetLine(description)}");
        foreach (var detail in details)
            Body.AppendLine($"--   {SqlText.GetLine(detail)}");
        foreach (var warning in warnings.OfType<MigrationWarning>())
        {
            var text = SqlText.GetLine(warning.Text);
            Body.AppendLine(warning.IsDataLoss ? $"-- !!!!!!!!!! DATA LOSS RISK: {text}" : $"-- !!! WARNING: {text}");
            (warning.IsDataLoss ? DataWarnings : Warnings).Add($"{SqlText.GetLine(description).TrimEnd('.')}: {text}");
        }
    }

    internal string Write(IList<string> introduction)
    {
        var script = new StringBuilder();
        foreach (var line in introduction)
            script.AppendLine($"-- {SqlText.GetLine(line)}".TrimEnd());
        AppendList(script, "!!!!!!!!!! DATA LOSS RISKS", DataWarnings);
        AppendList(script, "!!! WARNINGS", Warnings);
        AppendList(script, "NOT DONE BY THIS SCRIPT", Omissions);
        script.AppendLine().AppendLine("""
            -- These two settings only concern this connection. SQLite ignores the first one inside a transaction, and the script then cancels everything.
            PRAGMA foreign_keys = OFF;
            PRAGMA legacy_alter_table = ON;

            -- The results of the steps, and the messages of the end.
            DROP TABLE IF EXISTS temp.migration_checks;
            DROP TABLE IF EXISTS temp.migration_end;
            CREATE TEMPORARY TABLE migration_checks (Kind TEXT, Description TEXT, Found, Expected);
            CREATE TEMPORARY TABLE migration_end
            (
                "Nothing was changed: the foreign keys are on. Run the script outside a transaction." INTEGER NOT NULL,
                "Nothing was changed: the database is not like its saved structure. Read its structure again." INTEGER NOT NULL,
                "Nothing was changed: a command failed. Look at the first error." INTEGER NOT NULL
            );

            -- What the checks compare: for each column, its name, type, NOT NULL, place in the primary key, calculation and default.
            DROP VIEW IF EXISTS temp.migration_columns;
            DROP VIEW IF EXISTS temp.migration_parts;
            DROP VIEW IF EXISTS temp.migration_texts;
            CREATE TEMPORARY VIEW migration_columns AS SELECT m.name AS TableName,
                (SELECT group_concat(name || ', ' || type || ', ' || ("notnull" OR pk > 0) || ', ' || pk || ', ' || hidden || ', ' || ifnull(dflt_value, ''), ' | ')
                    FROM (SELECT * FROM pragma_table_xinfo(m.name) ORDER BY cid)) AS Columns
                FROM main.sqlite_master m WHERE m.type = 'table';
            CREATE TEMPORARY VIEW migration_parts AS SELECT m.name AS TableName,
                (SELECT count(DISTINCT id) FROM pragma_foreign_key_list(m.name)) || ' foreign keys, '
                || (SELECT count(*) FROM pragma_index_list(m.name) l JOIN pragma_index_xinfo(l.name) x WHERE l.origin <> 'c' AND x.key = 1 AND x."desc" = 1) || ' descending, '
                || (SELECT count(*) FROM pragma_index_list(m.name) l JOIN pragma_index_xinfo(l.name) x WHERE l.origin <> 'c' AND x.key = 1 AND x.coll <> 'BINARY' COLLATE NOCASE)
                || ' collations' AS Parts
                FROM main.sqlite_master m WHERE m.type = 'table';
            CREATE TEMPORARY VIEW migration_texts AS SELECT m.name AS OwnerName,
                ifnull((SELECT replace(group_concat(sql, char(10)), char(13), '') FROM (SELECT sql FROM main.sqlite_master
                    WHERE type IN ('index', 'trigger') AND sql IS NOT NULL AND tbl_name = m.name COLLATE NOCASE ORDER BY name)), '') AS Texts
                FROM main.sqlite_master m WHERE m.type IN ('table', 'view');

            -- This starts the transaction. Each command then has its own savepoint: some errors, for example a full disk, cancel the whole transaction,
            -- and the next command would otherwise be saved at once.
            SAVEPOINT migration;
            INSERT INTO temp.migration_checks SELECT 'command', 'The foreign keys are off', (SELECT foreign_keys FROM pragma_foreign_keys), 0;
            """);
        if (CanCheckForeignKeys)
            script.AppendLine($"INSERT INTO temp.migration_checks SELECT 'command', '{ViolationName}', Total, Total FROM (SELECT count(*) AS Total FROM pragma_foreign_key_check);");
        script.AppendLine().Append(Body);
        WriteEnd(script);
        return script.ToString();
    }

    private void WriteEnd(StringBuilder script)
    {
        var line = new string('=', 100);
        script.AppendLine($"-- {line}").AppendLine("-- END: EVERYTHING IS SAVED, OR NOTHING").AppendLine($"-- {line}").AppendLine();
        var count = CheckCount + 1;
        if (CanCheckForeignKeys)
        {
            count += 2;
            script.AppendLine($"""
                -- The script must not add rows that reference nothing. The ones that were already there do not count.
                INSERT INTO temp.migration_checks SELECT 'command', 'No new row references something that does not exist',
                    (SELECT max(count(*) - (SELECT Found FROM temp.migration_checks WHERE Description = '{ViolationName}'), 0) FROM pragma_foreign_key_check),
                    0;

                """);
        }

        script.AppendLine($"""
            -- The checks that failed. This list must be empty.
            SELECT Description AS "Failed check", Found, Expected FROM temp.migration_checks WHERE Found IS NOT Expected;

            -- This command fails and cancels everything when a check failed or is missing.
            INSERT OR ROLLBACK INTO temp.migration_end SELECT
                CASE WHEN (SELECT foreign_keys FROM pragma_foreign_keys) = 0 THEN 1 END,
                CASE WHEN NOT EXISTS (SELECT 1 FROM temp.migration_checks WHERE Kind = 'analysis' AND Found IS NOT Expected) THEN 1 END,
                CASE WHEN NOT EXISTS (SELECT 1 FROM temp.migration_checks WHERE Found IS NOT Expected)
                    AND (SELECT count(*) FROM temp.migration_checks WHERE Kind <> 'deletion') = {count} THEN 1 END;

            -- This saves the changes. After a cancellation, SQLite answers that this savepoint does not exist.
            RELEASE migration;

            PRAGMA legacy_alter_table = OFF;
            PRAGMA foreign_keys = ON;
            -- SQLite ignores the setting above while a transaction is open.
            SELECT CASE WHEN NOT EXISTS (SELECT 1 FROM temp.migration_end) THEN 'An error stopped the script. Nothing was changed.'
                WHEN (SELECT foreign_keys FROM pragma_foreign_keys) = 0 THEN 'A transaction is still open. Nothing is saved yet.'
                ELSE 'The whole script was run.' END AS Result;
            """);
    }

    private static void AppendList(StringBuilder script, string title, IList<string> lines)
    {
        if (lines.Count == 0)
            return;

        script.AppendLine("--").AppendLine($"-- {title} ({lines.Count})");
        foreach (var line in lines)
            script.AppendLine($"--   * {line}");
    }
}
