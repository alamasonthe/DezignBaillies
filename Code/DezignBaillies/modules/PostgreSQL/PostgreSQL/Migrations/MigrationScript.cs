using System.Text;

namespace PostgreSQL.Migrations;

/// <summary>Collects the commands and writes the whole script, in one transaction.</summary>
internal class MigrationScript
{
    private StringBuilder Body { get; set; } = new();
    private IList<string> DataWarnings { get; set; } = [];
    private IList<string> Warnings { get; set; } = [];
    private IList<string> Omissions { get; set; } = [];

    /// <summary>The title is written only when there is something under it.</summary>
    internal void AddSection(string title, IEnumerable<MigrationCommand> commands)
    {
        var isEmpty = true;
        foreach (var command in commands)
        {
            if (isEmpty)
            {
                var line = new string('=', 100);
                Body.AppendLine($"-- {line}").AppendLine($"-- {title}").AppendLine($"-- {line}").AppendLine();
            }
            isEmpty = false;
            Add(command);
        }
    }

    private void Add(MigrationCommand command)
    {
        var description = SqlText.GetLine(command.Description);
        Body.AppendLine($"-- {(command.Kind == CommandKindEnum.Omission ? "NOT DONE: " : "")}{description}");
        if (command.Kind == CommandKindEnum.Omission)
            Omissions.Add(description);
        foreach (var warning in command.Warnings)
        {
            var text = SqlText.GetLine(warning.Text);
            Body.AppendLine(warning.IsDataLoss ? $"-- !!!!!!!!!! DATA LOSS RISK: {text}" : $"-- !!! WARNING: {text}");
            (warning.IsDataLoss ? DataWarnings : Warnings).Add($"{description.TrimEnd('.')}: {text}");
        }
        if (command.Sql is { } sql)
            Body.AppendLine(command.Kind == CommandKindEnum.Active ? sql : SqlText.GetComment(sql));
        Body.AppendLine();
    }

    /// <summary>The commands alone, without introduction and without transaction.</summary>
    internal static string WriteCommands(IEnumerable<MigrationCommand> commands)
    {
        var script = new MigrationScript();
        foreach (var command in commands)
            script.Add(command);
        return script.Body.ToString().TrimEnd();
    }

    internal string Write(IList<string> introduction)
    {
        var script = new StringBuilder();
        foreach (var line in introduction)
            script.AppendLine($"-- {SqlText.GetLine(line)}".TrimEnd());
        AppendList(script, "!!!!!!!!!! DATA LOSS RISKS", DataWarnings);
        AppendList(script, "!!! WARNINGS", Warnings);
        AppendList(script, "NOT DONE BY THIS SCRIPT", Omissions);

        // PostgreSQL forgets a parameter that a cancelled transaction gave, so the last result tells the truth.
        script.AppendLine().AppendLine("""
            SET client_encoding = 'UTF8';
            BEGIN;
            SET LOCAL standard_conforming_strings = on;
            -- Every name is written with its schema.
            SET LOCAL search_path = '';
            -- A function can use another one that comes later.
            SET LOCAL check_function_bodies = off;

            """);
        script.Append(Body);
        script.AppendLine("""
            -- ====================================================================================================
            -- END: SAVE EVERYTHING, OR NOTHING AFTER AN ERROR
            -- ====================================================================================================

            SET CONSTRAINTS ALL IMMEDIATE;
            SET migration.result = 'The whole script was run.';
            COMMIT;
            SELECT coalesce(nullif(current_setting('migration.result', true), ''), 'Nothing was changed. Look at the first error.') AS "Result";
            RESET migration.result;
            """);
        return script.ToString();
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
