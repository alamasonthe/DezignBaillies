using DezignBaillies.Contracts.Structure;

namespace SQLite.Migrations;

/// <summary>Writes the script that creates one table alone, as it is.</summary>
internal static class TableCreationWriter
{
    internal static string GetVirtualCreation(ITable table) =>
        $"CREATE VIRTUAL TABLE {SqlText.Quote(table.Name)} USING {SqlText.Terminate(SqlText.GetProperty(table, PropertyNames.VirtualTable)!)}";

    internal static string Write(ITable table) => string.Join($"{Environment.NewLine}{Environment.NewLine}", MigrationPlan.IsVirtual(table) ? [GetVirtualCreation(table)] : GetCommands(table));

    private static IEnumerable<string> GetCommands(ITable table)
    {
        var name = SqlText.Quote(table.Name);
        var design = new TableDesign(table);
        var omissions = new List<string>();

        // The rest of the table is still useful without what the analysis could not read.
        foreach (var column in table.Columns.Where(column => column is { IsGenerated: true, GenerationExpression: null }))
        {
            design.Columns.Remove(column);
            omissions.Add($"Column {SqlText.Quote(column.Name)} of {name} is computed, but its calculation was not read.");
        }
        foreach (var constraint in table.CheckConstraints.Where(constraint => constraint.CheckClause is null))
        {
            design.CheckConstraints.Remove(constraint);
            omissions.Add($"Check constraint {SqlText.Quote(constraint.Name ?? "")} of {name}: its condition was not read.");
        }
        if (design.FindConflictProblem() is { } problem)
            omissions.Add($"Table {name} is written without some of its rules ON CONFLICT. {problem}");

        yield return design.GetCreation(table.Name);
        foreach (var index in table.Indexes)
        {
            if (index.Definition is { } definition)
                yield return SqlText.Terminate(definition);
            else
                omissions.Add($"Index {SqlText.Quote(index.Name)} of {name}: its SQL text was not read.");
        }

        omissions.AddRange(table.Triggers.Select(trigger => $"Trigger {SqlText.Quote(trigger.Name)} of {name}: this script only creates the table."));
        foreach (var omission in omissions)
            yield return $"-- NOT DONE: {SqlText.GetLine(omission)}";
    }
}
