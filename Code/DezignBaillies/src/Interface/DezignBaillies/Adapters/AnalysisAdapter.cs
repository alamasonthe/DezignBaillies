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
            var count = await structures.AnalyzeAsync(database,
                () => StatusChanged?.Invoke($"Analyzing database \"{database.Name}\"..."), _closing.Token);
            StatusChanged?.Invoke($"Database \"{database.Name}\" analyzed: {GetCountText(count)}.");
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

    internal static string GetCountText(int tableCount) => tableCount == 1 ? "1 table" : $"{tableCount} tables";

    // Called when the application closes. A structure that is not completely saved is not kept.
    public void Dispose()
    {
        _closing.Cancel();
        _closing.Dispose();
    }
}
