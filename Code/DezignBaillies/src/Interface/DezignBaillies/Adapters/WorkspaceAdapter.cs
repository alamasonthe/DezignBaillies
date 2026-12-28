using System.ComponentModel;
using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Adapters;

/// <summary>An opened database: its diagram, renewed after each analysis, even one started from another page.</summary>
public sealed class WorkspaceAdapter : INotifyPropertyChanged, IDisposable
{
    private IDatabase _database;
    private AnalysisAdapter _analysis;
    private DiagramAdapter _diagrams;
    private bool _isAnalyzed;
    private int _lastRequest;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Gives the reason why the diagram of a new analysis cannot be shown.</summary>
    public event Action<string>? DiagramFailed;

    public WorkspaceAdapter(IDatabase database, bool isAnalyzed, AnalysisAdapter analysis, DiagramAdapter diagrams)
    {
        _database = database;
        _isAnalyzed = isAnalyzed;
        _analysis = analysis;
        _diagrams = diagrams;
        _analysis.Completed += RenewDiagram;
    }

    public string Name => _database.Name;

    /// <summary>The object of a module that shows the diagram, or null when there is no diagram.</summary>
    public object? Viewer { get; set; }

    public bool CanAnalyze => !_analysis.IsRunning(_database);

    /// <summary>Text shown in place of the diagram.</summary>
    public string Message
    {
        get
        {
            if (Viewer is not null)
                return "";
            if (!CanAnalyze)
                return "The database is being analyzed...";

            return _isAnalyzed
                ? "The diagram could not be shown."
                : "This database has not been analyzed yet. Select Analyze to read its structure.";
        }
    }

    /// <returns>The reason of the failure, or null when the database can be shown.</returns>
    public Task<string?> OpenAsync() => _isAnalyzed ? LoadDiagramAsync() : Task.FromResult<string?>(null);

    public async Task AnalyzeAsync()
    {
        var analysis = _analysis.AnalyzeAsync(_database);
        NotifyChange();
        await analysis;
    }

    public void Dispose()
    {
        _analysis.Completed -= RenewDiagram;
        _lastRequest++;
        ReplaceViewer(null);
    }

    private async void RenewDiagram(IDatabase database, string? analysisError)
    {
        if (database.Id != _database.Id)
            return;

        _isAnalyzed |= analysisError is null;
        NotifyChange();
        if (analysisError is null && await LoadDiagramAsync() is { } error)
            DiagramFailed?.Invoke($"Database \"{Name}\" was analyzed, but its new diagram could not be shown: {error}");
    }

    // The previous diagram stays until the new one is ready.
    private async Task<string?> LoadDiagramAsync()
    {
        var request = ++_lastRequest;
        var (viewer, error) = await _diagrams.OpenAsync(_database);
        if (request != _lastRequest)
        {
            // The page is closed or waits for a more recent diagram.
            (viewer as IDisposable)?.Dispose();
            return null;
        }

        if (viewer is not null)
            ReplaceViewer(viewer);
        return error;
    }

    private void ReplaceViewer(object? viewer)
    {
        var previous = Viewer;
        Viewer = viewer;
        NotifyChange();
        (previous as IDisposable)?.Dispose();
    }

    // An empty name refreshes every property.
    private void NotifyChange() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
}
