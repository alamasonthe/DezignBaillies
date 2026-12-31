namespace PostgreSQL.Migrations;

/// <summary>All that the script does at once for one object, for example a table with its columns and its keys.</summary>
internal class MigrationStep
{
    internal string SchemaName { get; set; } = "";
    internal required string Name { get; set; }

    /// <summary>SQL that names the other objects that must already exist.</summary>
    internal string References { get; set; } = "";

    internal IList<MigrationCommand> Commands { get; set; } = [];

    /// <summary>
    /// Puts each step after the ones that it uses. PostgreSQL writes the schema before every name, so the SQL itself tells what it uses.
    /// The steps that use each other keep their order.
    /// </summary>
    internal static IList<MigrationStep> Order(IList<MigrationStep> steps)
    {
        var ordered = new List<MigrationStep>();
        var visited = new HashSet<MigrationStep>();
        foreach (var step in steps)
            Add(step);
        return ordered;

        void Add(MigrationStep step)
        {
            if (!visited.Add(step))
                return;
            foreach (var used in steps.Where(other => other != step && SqlText.Mentions(step.References, other.SchemaName, other.Name)))
                Add(used);
            ordered.Add(step);
        }
    }
}
