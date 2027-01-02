using System.Globalization;
using DezignBaillies.Contracts.Comparison;

namespace SqlServer.Migrations;

/// <summary>
/// Writes the whole script in the order that SQL Server needs: what blocks a change is removed first, each object comes after the ones that it uses,
/// and the foreign keys come when all the tables and their keys are there.
/// </summary>
internal class MigrationWriter(IDatabaseMigration migration)
{
    private MigrationScript Script { get; set; } = new();

    internal string Write()
    {
        var plan = new MigrationPlan(migration);
        var modules = new ModuleWriter(plan, Script);
        var tables = new TableWriter(plan, Script);

        Script.StartSection("SCHEMAS");
        WriteSchemas(plan);

        Script.StartSection("REMOVED FOR A MOMENT, BECAUSE THE CHANGES NEED IT");
        modules.DeleteRebuiltModules();
        tables.DeleteRebuiltParts();

        Script.StartSection("SYNONYMS, TYPES, SEQUENCES AND FUNCTIONS THAT THE TABLES USE");
        new SpecificDatabaseObjectWriter(plan, Script).Write();
        modules.WriteFunctionsOfTables();

        Script.StartSection("NEW TABLES");
        tables.CreateTables();

        Script.StartSection("COLUMNS OF THE EXISTING TABLES");
        tables.ChangeColumns();

        Script.StartSection("KEYS, CONSTRAINTS AND INDEXES");
        tables.CreateParts();

        Script.StartSection("VIEWS, FUNCTIONS AND PROCEDURES");
        modules.WriteModules();

        Script.StartSection("FOREIGN KEYS");
        tables.CreateForeignKeys();

        Script.StartSection("TRIGGERS");
        modules.WriteTriggers();

        Script.StartSection("DELETIONS: REMOVE THE COMMENT MARKS OF THE ONES THAT YOU REALLY WANT");
        modules.WriteDeletions();
        tables.WriteDeletions();
        new SpecificDatabaseObjectWriter(plan, Script).WriteDeletions();

        Script.StartSection("OTHER DIFFERENCES");
        foreach (var (difference, reason) in plan.Refused)
            Script.AddOmission($"{GetName(difference)}: {reason}");
        WriteUnreadDifferences();
        return Script.Write(GetIntroduction());
    }

    // The analysis does not read the schemas themselves, only the ones of the objects.
    private void WriteSchemas(MigrationPlan plan)
    {
        var existing = plan.ComparedTables.Select(table => table.SchemaName).Concat(plan.ComparedModules.Select(module => module.SchemaName)).Append("dbo").ToHashSet(StringComparer.OrdinalIgnoreCase);
        var names = plan.Differences.Where(difference => difference.State == DifferenceEnum.OnlyInReference && difference.SchemaName is not null)
            .Select(difference => difference.SchemaName).OfType<string>().Where(name => !existing.Contains(name)).Distinct(StringComparer.OrdinalIgnoreCase);
        foreach (var name in names)
            Script.Add($"Schema {SqlText.Quote(name)}", $"IF SCHEMA_ID({SqlText.GetText(name)}) IS NULL EXEC ({SqlText.GetText($"CREATE SCHEMA {SqlText.Quote(name)}")});");
    }

    private void WriteUnreadDifferences()
    {
        foreach (var difference in migration.Differences.Where(difference => difference.State == DifferenceEnum.NotComparable))
        {
            Script.AddOmission($"{GetName(difference)} cannot be compared. {DifferenceText.GetObstacle(difference)}");
        }
        foreach (var part in migration.Comparison.UnreadParts)
            Script.AddOmission(DifferenceText.GetUnreadPart(part));
    }

    private static string GetName(IDatabaseObjectDifference difference) => difference.OwnerName is null
        ? $"{DifferenceText.GetDatabaseObjectType(difference)} {SqlText.GetName(difference.SchemaName, difference.Name)}"
        : $"{DifferenceText.GetDatabaseObjectType(difference)} {SqlText.Quote(difference.Name)} of {SqlText.GetName(difference.SchemaName, difference.OwnerName)}";

    private IList<string> GetIntroduction() =>
    [
        $"Script to run on: {migration.ComparedName}",
        $"Model:            {migration.ReferenceName}",
        "",
        $"Structure of {migration.ComparedName}: {GetText(migration.ComparedAnalyzedAt)}",
        $"Structure of {migration.ReferenceName}: {GetText(migration.ReferenceAnalyzedAt)}",
        "The script only knows what these structures contain. Back up the database, then try the script on a copy.",
        "",
        "Everything is in one transaction. The first error cancels all the changes and stops the script.",
        "Other errors can follow, because SQL Server still reads the rest without running it. Only the first one matters.",
        "The message 'The whole script was run.' at the end tells that the changes are saved.",
        "The script needs a tool that knows GO, for example SQL Server Management Studio or sqlcmd.",
        "Nothing is deleted by default: the deletions are written as comments."
    ];

    private static string GetText(DateTimeOffset? date) => date?.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) ?? "unknown date";
}
