using DezignBaillies.Adapters;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Services;

public sealed class AnalysisService(IDatabaseStructureService structures, StatusService status) : IDisposable
{
    private CancellationTokenSource _closing = new();
    private ISet<int?> _running = new HashSet<int?>();
    private IDictionary<int, string> _errors = new Dictionary<int, string>();

    /// <summary>The analysis of a database is now waiting or in progress.</summary>
    public event Action<IDatabase>? Started;

    /// <summary>Gives the analyzed database and the reason of the failure, or null after a success.</summary>
    public event Action<IDatabase, string?>? Completed;

    /// <summary>Tells whether the analysis of a database is waiting or in progress.</summary>
    public bool IsRunning(IDatabase database) => _running.Contains(database.Id);

    /// <summary>Why the last analysis of a database failed, or null. It is forgotten when the application closes.</summary>
    public string? GetError(IDatabase database) => database.Id is { } id && _errors.TryGetValue(id, out var error) ? error : null;

    /// <summary>Analyzes a database, unless its analysis is already running. The result is given by Completed.</summary>
    public async Task GetStructureAsync(IDatabase database)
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
            var structure = await structures.GetStructureAsync(database,
                () => status.Show($"Reading the structure of database \"{database.Name}\"..."), _closing.Token);
            status.Show($"Structure of database \"{database.Name}\" read: {StructureAdapter.GetSummary(structure)}.");
            return null;
        }
        catch (Exception error) when (error is not OperationCanceledException || !_closing.IsCancellationRequested)
        {
            // The analysis comes from a module, so any exception is possible.
            status.Show($"Reading the structure of database \"{database.Name}\" failed.");
            return error.Message;
        }
    }

    // Called when the application closes. A structure that is not completely saved is not kept.
    public void Dispose()
    {
        _closing.Cancel();
        _closing.Dispose();
    }
}
