using System.Globalization;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Structure;

namespace PostgreSQL.Migrations;

/// <summary>
/// Writes the whole script in the order that PostgreSQL needs: what blocks a change is removed first, each object comes after the ones that it uses,
/// and the foreign keys, the rules, the policies and the triggers come when all the tables and the views are there.
/// </summary>
internal class MigrationWriter(IDatabaseMigration migration)
{
    internal string Write()
    {
        var plan = new MigrationPlan(migration);
        var rebuilt = new RebuiltObjects(plan);
        var tables = new TableWriter(plan, rebuilt);
        var modules = new ModuleWriter(plan, rebuilt, tables);
        var others = new SpecificDatabaseObjectWriter(plan);
        var script = new MigrationScript();

        script.AddSection("SCHEMAS AND EXTENSIONS", [.. GetSchemas(plan), .. others.GetExtensions()]);
        script.AddSection("REMOVED FOR A MOMENT, BECAUSE THE CHANGES NEED IT",
            [.. tables.RemoveLateParts(), .. MigrationStep.Order([.. modules.RemoveRebuilt(), .. tables.RemoveOtherParts()]).Reverse().SelectMany(step => step.Commands)]);

        // The simple objects come first when nothing decides the order.
        IList<MigrationStep> steps = [.. others.GetSteps(), .. modules.GetSteps(false), .. tables.GetSteps(), .. modules.GetSteps(true)];
        script.AddSection("TYPES, SEQUENCES, FUNCTIONS, TABLES AND VIEWS, EACH ONE AFTER THE ONES THAT IT USES", MigrationStep.Order(steps).SelectMany(step => step.Commands));
        script.AddSection("FOREIGN KEYS", tables.GetLateCommands(true));
        script.AddSection("TRIGGERS, RULES AND POLICIES", [.. tables.GetLateCommands(false), .. others.GetEventTriggers()]);
        script.AddSection("DELETIONS: REMOVE THE COMMENT MARKS OF THE ONES THAT YOU REALLY WANT", new DeletionWriter(plan).GetCommands());
        script.AddSection("OTHER DIFFERENCES", [.. plan.Refused.Select(item => MigrationCommand.CreateOmission($"{item.Change.Name}: {item.Reason}")), .. GetUnreadDifferences()]);
        return script.Write(GetIntroduction());
    }

    // The analysis does not read the schemas themselves, only the ones of the objects.
    private static IEnumerable<MigrationCommand> GetSchemas(MigrationPlan plan)
    {
        var existing = MigrationPlan.GetTables(plan.Compared).Select(table => table.SchemaName)
            .Concat(MigrationPlan.GetViews(plan.Compared).Concat(MigrationPlan.GetRoutines(plan.Compared)).Select(module => module.SchemaName)).Append("public").ToHashSet();
        var extensions = plan.GetNew<ISpecificDatabaseObject>().Where(item => item.Table is null && item.View is null).Select(item => SqlText.GetProperty(item, PropertyNames.Schema));
        return plan.Changes.Where(change => change.Compared is null).Select(change => change.Difference.SchemaName).Concat(extensions).OfType<string>()
            .Where(name => name.Length > 0 && !name.StartsWith("pg_", StringComparison.Ordinal) && !existing.Contains(name)).Distinct()
            .Select(name => MigrationCommand.Create($"Schema {SqlText.Quote(name)}", $"CREATE SCHEMA IF NOT EXISTS {SqlText.Quote(name)};"));
    }

    private IEnumerable<MigrationCommand> GetUnreadDifferences() => migration.Differences.Where(difference => difference.State == DifferenceEnum.NotComparable)
        .Select(difference => $"{new ObjectChange(difference).Name} cannot be compared. {DifferenceText.GetObstacle(difference)}")
        .Concat(migration.Comparison.UnreadParts.Select(DifferenceText.GetUnreadPart))
        .Select(MigrationCommand.CreateOmission);

    private IList<string> GetIntroduction() =>
    [
        $"Script to run on: {migration.ComparedName}",
        $"Model:            {migration.ReferenceName}",
        "",
        $"Structure of {migration.ComparedName}: {GetText(migration.ComparedAnalyzedAt)}",
        $"Structure of {migration.ReferenceName}: {GetText(migration.ReferenceAnalyzedAt)}",
        "The script only knows what these structures contain. Back up the database, then try the script on a copy.",
        "",
        "Run the whole script at once, outside a transaction. Everything is in one transaction: after an error, PostgreSQL cancels all the changes.",
        "If your tool stops at the first error, run ROLLBACK. If it continues, many other errors follow. Only the first one matters.",
        "The result 'The whole script was run.' at the end tells that the changes are saved.",
        "The tables that change are locked until the end, so the programs that use them wait.",
        "PostgreSQL does not check what the functions contain when the script creates them. Try them after the script.",
        "Nothing is deleted by default: the deletions are written as comments."
    ];

    private static string GetText(DateTimeOffset? date) => date?.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) ?? "unknown date";
}
