using DezignBaillies.Application.Diagrams;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Structure;

namespace TestSupport;

public class DatabaseDiagramServiceStub : IDatabaseDiagramService
{
    public IDiagramOptions DefaultOptions { get; set; } = new DiagramOptions();
    public IList<IDiagramOptions> RequestedOptions { get; set; } = [];
    public IList<IDatabaseStructure> Requested { get; set; } = [];
    public object Viewer { get; set; } = new();
    public string? Error { get; set; }
    public string? ViewerError { get; set; }
    public Func<Task<IDatabaseDiagram>>? Opening { get; set; }

    public Task<IDiagramOptions> GetDefaultOptionsAsync() => Task.FromResult(DefaultOptions);

    public IDiagramOptions CreateOptions(DiagramLayoutEnum layout, bool showTypes, IList<ColumnMarkEnum> marks) =>
        new DiagramOptions { Layout = layout, ShowTypes = showTypes, Marks = marks };

    Task<IDatabaseDiagram> IDatabaseDiagramService.GenerateAsync(IDiagramContent content, IDiagramOptions options)
    {
        RequestedOptions.Add(options);
        Requested.Add(content.Structure);
        if (Opening is not null)
            return Opening();

        return Error is null ? Task.FromResult<IDatabaseDiagram>(new DatabaseDiagram { Text = $"diagram {Requested.Count}" }) : throw new InvalidOperationException(Error);
    }

    // A test can prepare a diagram with its own viewer.
    public Task<object> CreateViewerAsync(IDatabaseDiagram diagram) =>
        ViewerError is null ? Task.FromResult(diagram.Viewer ?? Viewer) : throw new InvalidOperationException(ViewerError);
}
