using System.ComponentModel;
using DezignBaillies.Adapters;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.Services;

namespace DezignBaillies.ViewModels.Workspace;

/// <summary>
/// The diagram on the screen, with its viewer. It follows the requests that it receives: only the last one is shown,
/// and the previous diagram stays until the new one is ready.
/// </summary>
public sealed class DiagramViewModel(IDatabase database, PerspectivesViewModel perspectives, DiagramService diagrams, IObjectDependencyService dependencies)
    : INotifyPropertyChanged, IDisposable
{
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The diagram is another one, so the page must be refreshed.</summary>
    public event Action? Changed;

    /// <summary>The diagram of this request is on the screen.</summary>
    public event Action<DiagramRequestViewModel>? Shown;

    /// <summary>A request failed. The page returns to the choices of the given one, which is the last that gave a diagram, if any.</summary>
    public event Action<DiagramRequestViewModel>? Failed;

    public event Action<string>? TableClicked;

    public event Action<string>? TableDragged;

    public event Action<ColumnMarkEnum, string>? MarkClicked;

    /// <summary>The diagram shown at this moment, or null.</summary>
    public IDatabaseDiagram? Current { get; set; }

    /// <summary>The last request, even when its diagram is not ready yet. Null when no diagram is expected.</summary>
    public DiagramRequestViewModel? LastRequest { get; set; }

    /// <summary>The last request that gave a diagram. It stays when the diagram is cleared, because its options return after a failure.</summary>
    public DiagramRequestViewModel? ShownRequest { get; set; }

    /// <summary>The object shown at this moment. Without table, it has its SQL text but no diagram, so no request.</summary>
    public ListItemViewModel? Item { get; set; }

    /// <summary>The exploration on the screen. Null without diagram, and for the entire database.</summary>
    public IExploration? Exploration => Current is null ? null : ShownRequest!.Exploration;

    public bool IsEntireDatabase => Current is not null && Exploration is null;

    public object? Viewer => Current?.Viewer;

    public bool CanSave => Current is not null;

    /// <summary>The view, the stored procedure or the function shown at this moment, or null.</summary>
    public DependentItemViewModel? SqlSource => Item as DependentItemViewModel;

    /// <summary>Name of the diagram shown at this moment.</summary>
    public string Name => Item switch
    {
        TableItemViewModel item => $"{database.Name} - {item.Table.Name}",
        DependentItemViewModel item => $"{database.Name} - {item.Source.Name}",
        { } item => $"{database.Name} - {item.Name}",
        null => database.Name
    };

    /// <summary>Number of tables in the diagram shown at this moment, and of the tables that a perspective lost.</summary>
    public string TableCount
    {
        get
        {
            if (Current is null)
                return "";

            var count = ShownRequest!.Content.Structure.Schemas.Sum(schema => schema.Tables.Count);
            var missing = Item is PerspectiveItemViewModel item
                ? item.Perspective.Tables.Count - perspectives.FindTables(ShownRequest.Structure, item).Count
                : 0;
            return missing > 0 ? $"{StructureAdapter.GetTableText(count)}, {missing} missing" : StructureAdapter.GetTableText(count);
        }
    }

    /// <summary>Why some tables show more than the used columns, or an empty text.</summary>
    public string ColumnsNotice
    {
        get
        {
            if (Current is null || ShownRequest!.ColumnDisplay.Display != ColumnDisplayEnum.KeysAndUsedColumns || SqlSource is not { } item)
                return "";

            var columns = dependencies.FindUsedColumns(item.Source);
            if (item.Tables?.Any(table => !columns.ContainsKey(table.Table)) == true)
                return "The used columns are not known yet, so all the columns are shown. Select Analyze to read them.";

            return columns.Values.Count(list => list is null) switch
            {
                0 => "",
                1 => "1 table shows all its columns, because the used ones are not all known.",
                var count => $"{count} tables show all their columns, because the used ones are not all known."
            };
        }
    }

    /// <param name="name">Name shown to the user.</param>
    /// <param name="changedTableId">The table that the user has just changed. The same viewer then continues, so the user keeps their bearings.</param>
    /// <param name="canKeepDiagram">Whether nothing moves when the same tables are already on the screen.</param>
    /// <returns>The reason of the failure, or null when the diagram is shown or when a more recent request replaced it.</returns>
    public async Task<string?> ShowAsync(DiagramRequestViewModel request, string name, string? changedTableId, bool canKeepDiagram)
    {
        LastRequest = request;
        if (canKeepDiagram && Current is not null && request.HasSameLook(ShownRequest!))
        {
            Take(request);
            Changed?.Invoke();
            Shown?.Invoke(request);
            return null;
        }

        var (diagram, error) = await diagrams.GenerateAsync(name, request.Content, request.Options);
        var continuedViewer = changedTableId is not null && diagram?.Format == Current?.Format
            ? Viewer as IExplorableViewer : null;
        if (diagram is not null && continuedViewer is null && request == LastRequest)
            error = await diagrams.CreateViewerAsync(name, diagram);
        if (request != LastRequest)
        {
            // The page is closed or waits for a more recent diagram.
            (diagram?.Viewer as IDisposable)?.Dispose();
            return null;
        }

        if (diagram is null || error is not null)
        {
            LastRequest = ShownRequest;
            Failed?.Invoke(ShownRequest ?? request);
            return error;
        }

        Take(request);
        if (continuedViewer is null)
            Connect(diagram.Viewer, request.Content.ExplorableTables);
        else
        {
            continuedViewer.ClickableTables = request.Content.ExplorableTables;
            continuedViewer.Show(diagram.Text, changedTableId!);
            diagram.Viewer = continuedViewer;
        }

        Replace(diagram);
        Shown?.Invoke(request);
        return null;
    }

    private void Take(DiagramRequestViewModel request)
    {
        ShownRequest = request;
        Item = request.Item;
    }

    private void Connect(object? newViewer, IList<string> explorableTables)
    {
        if (newViewer is IExplorableViewer viewer)
        {
            viewer.ClickableTables = explorableTables;
            viewer.TableClicked += id => TableClicked?.Invoke(id);
            viewer.TableDragged += id => TableDragged?.Invoke(id);
        }

        if (newViewer is IMarkableViewer markableViewer)
            markableViewer.MarkClicked += (mark, columnId) => MarkClicked?.Invoke(mark, columnId);
    }

    /// <summary>Removes the diagram. An object without table stays, for its SQL text.</summary>
    public void Clear(ListItemViewModel? item)
    {
        // A diagram still being generated is ignored.
        LastRequest = null;
        Item = item;
        Replace(null);
    }

    private void Replace(IDatabaseDiagram? diagram)
    {
        var previous = Viewer;
        Current = diagram;
        Changed?.Invoke();
        if (previous != Viewer)
            (previous as IDisposable)?.Dispose();
    }

    /// <returns>The reason of the failure, or null when the file is written.</returns>
    public Task<string?> SaveAsync(IDatabaseDiagram diagram, string path) => diagrams.SaveAsync(diagram, path);

    /// <summary>Refreshes every property on the screen.</summary>
    public void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));

    public void Dispose()
    {
        LastRequest = null;
        Replace(null);
    }
}
