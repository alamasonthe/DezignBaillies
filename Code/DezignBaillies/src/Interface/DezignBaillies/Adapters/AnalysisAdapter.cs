using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Adapters;

public sealed class AnalysisAdapter(IDatabaseStructureService structures) : IDisposable
{
    private CancellationTokenSource _closing = new();

    public event Action<string>? StatusChanged;

    /// <returns>The reason of the failure, or null when the analysis is finished or stopped.</returns>
    public async Task<string?> AnalyzeAsync(IDatabase database)
    {
        try
        {
            var structure = await structures.AnalyzeAsync(database,
                () => StatusChanged?.Invoke($"Analyzing database \"{database.Name}\"..."), _closing.Token);
            StatusChanged?.Invoke($"Database \"{database.Name}\" analyzed: {GetSummary(structure)}.");
            return null;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception error)
        {
            // The analysis comes from a module, so any exception is possible.
            StatusChanged?.Invoke($"Analysis of database \"{database.Name}\" failed.");
            return error.Message;
        }
    }

    internal static string GetTableText(int count) => GetCountText(count, "table");

    // Views and stored procedures are mentioned only when there are some.
    private static string GetSummary(IDatabaseStructure structure)
    {
        var views = structure.Schemas.Sum(schema => schema.Views.Count);
        var storedProcedures = structure.Schemas.Sum(schema => schema.StoredProcedures.Count);

        var summary = GetTableText(structure.Schemas.Sum(schema => schema.Tables.Count));
        if (views > 0)
            summary += $", {GetCountText(views, "view")}";
        if (storedProcedures > 0)
            summary += $", {GetCountText(storedProcedures, "stored procedure")}";
        return summary;
    }

    private static string GetCountText(int count, string name) => count == 1 ? $"1 {name}" : $"{count} {name}s";

    // Called when the application closes. A structure that is not completely saved is not kept.
    public void Dispose()
    {
        _closing.Cancel();
        _closing.Dispose();
    }
}
