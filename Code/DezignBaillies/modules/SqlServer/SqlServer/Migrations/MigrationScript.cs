using System.Text;

namespace SqlServer.Migrations;

/// <summary>
/// Collects the commands and writes the whole script. Each command is in its own batch, and nothing runs any more after the first error.
/// </summary>
internal class MigrationScript
{
    private StringBuilder Body { get; set; } = new();
    private IList<string> DataWarnings { get; set; } = [];
    private IList<string> Warnings { get; set; } = [];
    private IList<string> Omissions { get; set; } = [];
    private string? PendingSection { get; set; }

    // Even an error of syntax, which does not cancel the transaction, stops the script here.
    private static string Guard { get; set; } = "IF @@ERROR <> 0 OR @@TRANCOUNT = 0 SET NOEXEC ON;";

    /// <summary>False for a script that only shows its commands, without transaction.</summary>
    internal bool HasGuards { get; set; } = true;

    /// <summary>The title is written only when the section is not empty.</summary>
    internal void StartSection(string title) => PendingSection = title;

    internal void Add(string description, string sql, params IList<MigrationWarning?> warnings)
    {
        WriteDescription(description, warnings);
        Body.AppendLine(sql).AppendLine("GO");
        if (HasGuards)
            Body.AppendLine(Guard).AppendLine("GO");
        Body.AppendLine();
    }

    /// <summary>
    /// Writes the command that creates or changes a view, a function, a procedure or a trigger. SQL Server keeps everything that is in the same batch
    /// with the object, so the description is in another one.
    /// </summary>
    internal void AddModule(string description, string sql, params IList<MigrationWarning?> warnings)
    {
        WriteDescription(description, warnings);
        Body.AppendLine("GO").AppendLine(sql).AppendLine("GO").AppendLine(Guard).AppendLine("GO").AppendLine();
    }

    /// <summary>Writes a command that does nothing until the user removes the comment marks.</summary>
    internal void AddInactive(string description, string sql, params IList<MigrationWarning?> warnings)
    {
        WriteDescription(description, warnings);
        Body.AppendLine(SqlText.GetComment($"{sql}\nGO\n{Guard}\nGO")).AppendLine();
    }

    /// <summary>Something that the script does not do.</summary>
    internal void AddOmission(string text, string? sql = null)
    {
        Omissions.Add(SqlText.GetLine(text));
        WriteDescription($"NOT DONE: {text}", []);
        if (sql is not null)
            Body.AppendLine(SqlText.GetComment(sql));
        Body.AppendLine();
    }

    private void WriteDescription(string description, IEnumerable<MigrationWarning?> warnings)
    {
        if (PendingSection is { } section)
        {
            var line = new string('=', 100);
            Body.AppendLine($"-- {line}").AppendLine($"-- {section}").AppendLine($"-- {line}").AppendLine();
            PendingSection = null;
        }

        Body.AppendLine($"-- {SqlText.GetLine(description)}");
        foreach (var warning in warnings.OfType<MigrationWarning>())
        {
            var text = SqlText.GetLine(warning.Text);
            Body.AppendLine(warning.IsDataLoss ? $"-- !!!!!!!!!! DATA LOSS RISK: {text}" : $"-- !!! WARNING: {text}");
            (warning.IsDataLoss ? DataWarnings : Warnings).Add($"{SqlText.GetLine(description).TrimEnd('.')}: {text}");
        }
    }

    /// <summary>The commands alone, without introduction and without transaction.</summary>
    internal string WriteCommands() => Body.ToString().TrimEnd();

    internal string Write(IList<string> introduction)
    {
        var script = new StringBuilder();
        foreach (var line in introduction)
            script.AppendLine($"-- {SqlText.GetLine(line)}".TrimEnd());
        AppendList(script, "!!!!!!!!!! DATA LOSS RISKS", DataWarnings);
        AppendList(script, "!!! WARNINGS", Warnings);
        AppendList(script, "NOT DONE BY THIS SCRIPT", Omissions);
        script.AppendLine().AppendLine($"""
            SET ANSI_NULLS, ANSI_PADDING, ANSI_WARNINGS, ARITHABORT, CONCAT_NULL_YIELDS_NULL, QUOTED_IDENTIFIER, XACT_ABORT, NOCOUNT ON;
            SET NUMERIC_ROUNDABORT OFF;
            GO
            IF DB_ID() <= 4
            BEGIN
                RAISERROR(N'Select the database to change before you run this script.', 16, 1);
                SET NOEXEC ON;
            END;
            GO
            BEGIN TRANSACTION;
            GO

            """);
        script.Append(Body);
        script.AppendLine("""
            COMMIT TRANSACTION;
            PRINT N'The whole script was run.';
            GO
            SET NOEXEC OFF;
            GO
            IF @@TRANCOUNT > 0
            BEGIN
                ROLLBACK TRANSACTION;
                PRINT N'An error stopped the script. Nothing was changed.';
            END;
            GO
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
