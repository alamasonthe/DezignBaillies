namespace PostgreSQL.Migrations;

/// <summary>What the user must check before running a command.</summary>
internal class MigrationWarning(string text, bool isDataLoss = false)
{
    internal string Text { get; set; } = text;

    /// <summary>The command can lose or change values.</summary>
    internal bool IsDataLoss { get; set; } = isDataLoss;
}
