namespace SQLite.Migrations;

/// <summary>One command of the script, or a check that must give the expected value.</summary>
internal class MigrationCommand(string sql)
{
    /// <summary>The command, or the query of the check between parentheses.</summary>
    internal string Sql { get; set; } = sql;

    /// <summary>What the check proves. Null for a command.</summary>
    internal string? CheckDescription { get; set; }

    /// <summary>SQL of the expected value of the check.</summary>
    internal string? Expected { get; set; }

    internal static MigrationCommand CreateCheck(string description, string query, string expected) => new(query) { CheckDescription = description, Expected = expected };

    internal static MigrationCommand CreateExistenceCheck(string description, string type, string name, bool exists) => CreateCheck(description,
        $"(SELECT count(*) FROM sqlite_master WHERE type = {SqlText.GetText(type)} AND name = {SqlText.GetText(name)} COLLATE NOCASE)", exists ? "1" : "0");
}
