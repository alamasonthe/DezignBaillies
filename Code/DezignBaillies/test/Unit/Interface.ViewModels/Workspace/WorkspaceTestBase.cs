using DezignBaillies.Application;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.Services;
using DezignBaillies.ViewModels.Workspace;
using TestSupport;
using Xunit;

namespace Unit;

/// <summary>Opens the page of a database with stubs. Its parts work together, so each one is tested in this page.</summary>
public abstract class WorkspaceTestBase : IDisposable
{
    protected EntityFactory Factory { get; set; } = new();
    protected StatusService Status { get; set; } = new();
    protected DatabaseStructureServiceStub Structures { get; set; }
    protected DatabaseDiagramServiceStub Diagrams { get; set; } = new() { Viewer = new ViewerStub() };
    protected DiagramContentServiceStub Contents { get; set; } = new();
    protected DefaultDisplayServiceStub Defaults { get; set; } = new();
    protected TaskCompletionSource<IDatabaseStructure> Structure { get; set; } = new();
    protected AnalysisService Analysis { get; set; }
    protected PerspectiveRepositoryStub Perspectives { get; set; } = new();
    protected FavoriteServiceStub Favorites { get; set; } = new();
    protected SqlExecutionServiceStub Executions { get; set; } = new();
    protected ExportServiceStub Exports { get; set; } = new();
    protected PathServiceStub Paths { get; set; } = new();
    protected IList<string> Errors { get; set; } = [];

    protected WorkspaceTestBase()
    {
        Structures = new DatabaseStructureServiceStub { Analysis = () => Structure.Task };
        Analysis = new AnalysisService(Structures, Status);
    }

    public void Dispose() => Analysis.Dispose();

    protected IList<string> GetVisible(WorkspaceViewModel workspace)
    {
        Assert.NotNull(workspace.Diagram.Current);
        return Contents.Visible;
    }

    protected async Task AnalyzeAgainAsync(WorkspaceViewModel workspace)
    {
        Structure = new TaskCompletionSource<IDatabaseStructure>();
        Structure.SetResult(Structures.Saved);
        await workspace.GetStructureAsync();
    }

    // Table1 is referenced by Table2, then Table2 by Table3, and so on. Table1 is shown with Table2.
    protected async Task<ExplorableViewerStub> OpenOrdersAsync()
    {
        Structures.Saved = SampleStructures.CreateChain();
        var workspace = await OpenAsync(1, true);
        var viewer = new ExplorableViewerStub { Workspace = workspace };
        Diagrams.Viewer = viewer;
        workspace.Selection.Show(workspace.Selection.Tables.Items[0]);
        return viewer;
    }

    protected static string GetUsers(WorkspaceViewModel workspace) => string.Join(", ", workspace.Selection.Tables.TableUsages!.Rows
        .Select(row => row is TableUsageViewModel user ? user.Description : $"[{row}]"));

    protected sealed class ExplorableViewerStub : IExplorableViewer, IMarkableViewer, IDisposable
    {
        public IDictionary<DiagramColumnMarkEnum, IDictionary<string, bool>> ColumnMarks { get; set; } = new Dictionary<DiagramColumnMarkEnum, IDictionary<string, bool>>();
        private Action<DiagramColumnMarkEnum, string>? _markClicked;
        private Action<string>? _tableClicked;

        // A test can use this viewer for several diagrams. The real ones are new, so only the last subscription counts.
        public event Action<DiagramColumnMarkEnum, string>? MarkClicked
        {
            add => _markClicked = value;
            remove => _markClicked = null;
        }

        public event Action<string>? TableClicked
        {
            add => _tableClicked = value;
            remove => _tableClicked = null;
        }

        public void ClickStar(string columnId) => _markClicked?.Invoke(DiagramColumnMarkEnum.Favorite, columnId);
        public void ClickBookmark(string columnId) => _markClicked?.Invoke(DiagramColumnMarkEnum.PerspectiveFavorite, columnId);

        public WorkspaceViewModel Workspace { get; set; } = null!;
        public IList<string> ClickableTables { get; set; } = [];
        public IList<(string Diagram, string TableId)> Shown { get; set; } = [];
        public int DisposeCount { get; set; }

        public IList<string>? SelectedTables { get; set; }

        public event Action<string>? TableDragged;

        public void Drag(string tableId) => TableDragged?.Invoke(tableId);

        public void Click(string tableId) => _tableClicked?.Invoke(tableId);
        public void Show(string diagram, string tableId) => Shown.Add((diagram, tableId));
        public void Dispose() => DisposeCount++;
    }

    protected DisplayModelRepositoryStub Models { get; set; } = new();

    protected static string GetNames(WorkspaceViewModel workspace) => string.Join(' ', workspace.Selection.Tables.Items.Select(item => item.Name));

    protected IDatabase CreateDatabase(int id) =>
        Factory.CreateDatabase(id, "Sales", null, null, null);

    protected WorkspaceViewModel CreateWorkspace(int id, bool isAnalyzed) => new WorkspaceSetup
    {
        Status = Status,
        Structures = Structures,
        Diagrams = Diagrams,
        Contents = Contents,
        Defaults = Defaults,
        Perspectives = Perspectives,
        Favorites = Favorites,
        Models = Models,
        Executions = Executions,
        Exports = Exports,
        Paths = Paths
    }.Create(CreateDatabase(id), isAnalyzed, Analysis);

    protected async Task<WorkspaceViewModel> OpenAsync(int id, bool isAnalyzed)
    {
        var workspace = CreateWorkspace(id, isAnalyzed);
        workspace.DiagramFailed += Errors.Add;
        Assert.Null(await workspace.OpenAsync());
        return workspace;
    }
}
