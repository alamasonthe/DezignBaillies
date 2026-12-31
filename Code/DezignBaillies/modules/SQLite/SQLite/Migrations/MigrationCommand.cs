using DezignBaillies.Contracts.Structure;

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

    /// <summary>
    /// The indexes and the triggers disappear with their table or their view, and the script creates them again from their analysis. So their whole text
    /// is compared, not only their name. A tool can change the ends of the lines of the script, so they do not count.
    /// </summary>
    internal static MigrationCommand CreateTextsCheck(string description, string ownerName, IEnumerable<IIndex> indexes, IEnumerable<ITrigger> triggers)
    {
        var texts = indexes.Select(index => (index.Name, index.Definition)).Concat(triggers.Select(trigger => (trigger.Name, trigger.Definition)))
            .OrderBy(item => item.Name, StringComparer.Ordinal).Select(item => item.Definition);
        return CreateCheck(description, $"(SELECT Texts FROM temp.migration_texts WHERE OwnerName = {SqlText.GetText(ownerName)})",
            $"replace({SqlText.GetText(string.Join("\n", texts))}, char(13), '')");
    }
}
