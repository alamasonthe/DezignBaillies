using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Adapters;

/// <summary>Describes the structure of a database in words.</summary>
public static class StructureAdapter
{
    public static string GetTableText(int count) => GetCountText(count, "table");

    /// <summary>What an analysis found. Only the tables are mentioned when there are none.</summary>
    public static string GetSummary(IDatabaseStructure structure)
    {
        var views = structure.Schemas.Sum(schema => schema.Views.Count);
        var storedProcedures = structure.Schemas.Sum(schema => schema.StoredProcedures.Count);
        var functions = structure.Schemas.Sum(schema => schema.Functions.Count);

        var summary = GetTableText(structure.Schemas.Sum(schema => schema.Tables.Count));
        if (views > 0)
            summary += $", {GetCountText(views, "view")}";
        if (storedProcedures > 0)
            summary += $", {GetCountText(storedProcedures, "stored procedure")}";
        if (functions > 0)
            summary += $", {GetCountText(functions, "function")}";

        var allTables = structure.Schemas.SelectMany(schema => schema.Tables).ToList();
        var allViews = structure.Schemas.SelectMany(schema => schema.Views).ToList();
        var indexes = allTables.Sum(table => table.Indexes.Count) + allViews.Sum(view => view.Indexes.Count);
        var triggers = allTables.Sum(table => table.Triggers.Count) + allViews.Sum(view => view.Triggers.Count);
        if (indexes > 0)
            summary += indexes == 1 ? ", 1 index" : $", {indexes} indexes";
        if (triggers > 0)
            summary += $", {GetCountText(triggers, "trigger")}";
        return summary;
    }

    private static string GetCountText(int count, string name) => count == 1 ? $"1 {name}" : $"{count} {name}s";
}
