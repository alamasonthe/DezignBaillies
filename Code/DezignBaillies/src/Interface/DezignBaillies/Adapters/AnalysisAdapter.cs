using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Adapters;

public sealed class AnalysisAdapter(IDatabaseStructureService structures) : IDisposable
{
    private CancellationTokenSource _closing = new();
    private ISet<int?> _running = new HashSet<int?>();
    private IDictionary<int, string> _errors = new Dictionary<int, string>();

    public event Action<string>? StatusChanged;

    /// <summary>The analysis of a database is now waiting or in progress.</summary>
    public event Action<IDatabase>? Started;

    /// <summary>Gives the analyzed database and the reason of the failure, or null after a success.</summary>
    public event Action<IDatabase, string?>? Completed;

    /// <summary>Tells whether the analysis of a database is waiting or in progress.</summary>
    public bool IsRunning(IDatabase database) => _running.Contains(database.Id);

    /// <summary>Why the last analysis of a database failed, or null. It is forgotten when the application closes.</summary>
    public string? GetError(IDatabase database) => database.Id is { } id && _errors.TryGetValue(id, out var error) ? error : null;

    /// <summary>Analyzes a database, unless its analysis is already running. The result is given by Completed.</summary>
    public async Task AnalyzeAsync(IDatabase database)
    {
        if (!_running.Add(database.Id))
            return;

        Started?.Invoke(database);
        string? error;
        try
        {
            error = await RunAsync(database);
        }
        catch (OperationCanceledException)
        {
            // The application is closing.
            return;
        }
        finally
        {
            _running.Remove(database.Id);
        }

        if (database.Id is { } id)
        {
            _errors.Remove(id);
            if (error is not null)
                _errors.Add(id, error);
        }
        Completed?.Invoke(database, error);
    }

    private async Task<string?> RunAsync(IDatabase database)
    {
        try
        {
            var structure = await structures.AnalyzeAsync(database,
                () => StatusChanged?.Invoke($"Analyzing database \"{database.Name}\"..."), _closing.Token);
            StatusChanged?.Invoke($"Database \"{database.Name}\" analyzed: {GetSummary(structure)}.");
            return null;
        }
        catch (Exception error) when (error is not OperationCanceledException || !_closing.IsCancellationRequested)
        {
            // The analysis comes from a module, so any exception is possible.
            StatusChanged?.Invoke($"Analysis of database \"{database.Name}\" failed.");
            return error.Message;
        }
    }

    internal static string GetTableText(int count) => GetCountText(count, "table");

    // Only the tables are mentioned when there are none.
    private static string GetSummary(IDatabaseStructure structure)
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

    // Called when the application closes. A structure that is not completely saved is not kept.
    public void Dispose()
    {
        _closing.Cancel();
        _closing.Dispose();
    }
}
