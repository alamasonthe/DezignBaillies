using System.ComponentModel;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Services;

namespace DezignBaillies.ViewModels.Workspace;

/// <summary>The first rows of a table or of a view. They stay in memory only while they are on the screen.</summary>
public sealed class FirstRowsViewModel(IDatabase database, ObjectContentService contents) : INotifyPropertyChanged
{
    private CancellationTokenSource? _reading;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The table or the view that was asked last, or null.</summary>
    public ListItemViewModel? Source { get; set; }

    public IList<string> ColumnNames { get; set; } = [];

    /// <summary>One value for each column. NULL is null.</summary>
    public IList<IList<string?>> Rows { get; set; } = [];

    /// <summary>What happens, why there is no row, or how many rows are shown.</summary>
    public string Message { get; set; } = "";

    public bool IsReading => _reading is not null;

    public bool CanRefresh => Source is not null && !IsReading;

    /// <summary>Forgets the rows, and cancels their reading.</summary>
    public void Clear() => Replace(null, [], [], "");

    /// <summary>Reads the first rows. The previous query is cancelled first.</summary>
    public async Task ReadAsync(ListItemViewModel source)
    {
        Clear();
        var (schemaName, name) = source switch
        {
            TableItemViewModel item => (item.Table.SchemaName, item.Table.Name),
            DependentItemViewModel item => (item.Source.SchemaName, item.Source.Name),
            _ => throw new ArgumentException("Only a table or a view has rows.", nameof(source))
        };

        using var reading = new CancellationTokenSource();
        _reading = reading;
        Source = source;
        Message = "Reading the data...";
        NotifyChange();
        try
        {
            var (result, error) = await contents.ReadFirstRowsAsync(database, schemaName, name, reading.Token);
            if (_reading == reading)
                Replace(source, result?.ColumnNames ?? [], result?.Rows ?? [], error ?? GetCountText(result!.Rows.Count));
        }
        catch (OperationCanceledException)
        {
            // Another query, or nothing, replaced this one.
            if (_reading == reading)
                Replace(source, [], [], "The reading was canceled.");
        }
    }

    public Task RefreshAsync() => CanRefresh ? ReadAsync(Source!) : Task.CompletedTask;

    /// <summary>The user no longer wants to wait. Nothing is read again until they ask for it.</summary>
    public void Cancel()
    {
        if (IsReading)
            Replace(Source, [], [], "The reading was canceled.");
    }

    private string GetCountText(int count) => count == 0 ? "There are no rows."
        : count >= contents.MaximumRowCount ? $"First {count} rows. There may be more."
        : count == 1 ? "1 row." : $"{count} rows.";

    private void Replace(ListItemViewModel? source, IList<string> columnNames, IList<IList<string?>> rows, string message)
    {
        var previous = _reading;
        _reading = null;
        (Source, ColumnNames, Rows, Message) = (source, columnNames, rows, message);
        previous?.Cancel();
        NotifyChange();
    }

    // An empty name refreshes every property.
    private void NotifyChange() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
}
