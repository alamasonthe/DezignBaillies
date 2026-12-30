using System.IO;
using DezignBaillies.Services;
using DezignBaillies.Application;
using DezignBaillies.Application.Diagrams;
using DezignBaillies.Application.Structure;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.Contracts.Persistence;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DiagramServiceTests
{
    [Fact]
    public async Task ViewerIsReturnedAndProgressIsShown()
    {
        var diagrams = new DiagramsStub();
        var (viewer, error, statuses) = await OpenAsync(diagrams);
        Assert.Same(diagrams.Viewer, viewer);
        Assert.Null(error);
        Assert.Equal(["Generating diagram for \"Sales\"...", "Diagram for \"Sales\" generated."], statuses);
    }

    [Fact]
    public async Task FailureReturnsItsReason()
    {
        var (viewer, error, statuses) = await OpenAsync(new DiagramsStub { Error = "No viewer." });
        Assert.Null(viewer);
        Assert.Equal("No viewer.", error);
        Assert.Equal("Diagram for \"Sales\" failed.", statuses[^1]);
    }

    [Fact]
    public async Task FailureOfTheViewerReturnsItsReason()
    {
        var (viewer, error, statuses) = await OpenAsync(new DiagramsStub { ViewerError = "No browser." });
        Assert.Null(viewer);
        Assert.Equal("No browser.", error);
        Assert.Equal("Diagram for \"Sales\" failed.", statuses[^1]);
    }

    [Fact]
    public async Task TextIsSavedUnchangedAndTheFileNameIsShown()
    {
        var storage = new StorageStub();
        var (error, statuses) = await SaveAsync(storage);
        Assert.Null(error);
        Assert.Equal(("C:\\Diagrams\\Sales.mmd", "text\n"), storage.Saved);
        Assert.Equal(["Diagram saved to \"Sales.mmd\"."], statuses);
    }

    [Fact]
    public async Task FailedWritingReturnsItsReason()
    {
        var (error, statuses) = await SaveAsync(new StorageStub { Error = new IOException("The disk is full.") });
        Assert.Equal("The disk is full.", error);
        Assert.Empty(statuses);

        (error, _) = await SaveAsync(new StorageStub { Error = new UnauthorizedAccessException("Access to 'Sales.tmp' is denied.") });
        Assert.Equal("Access to this file or folder is denied.", error);
    }

    private static async Task<(string? Error, IList<string> Statuses)> SaveAsync(StorageStub storage)
    {
        var statuses = new List<string>();
        var status = new StatusService();
        var service = new DiagramService(new ExplorationStub(), new DiagramsStub(), storage, new FavoritesStub(), status);
        status.Changed += statuses.Add;
        return (await service.SaveAsync(new DatabaseDiagram { Text = "text\n" }, "C:\\Diagrams\\Sales.mmd"), statuses);
    }

    private static async Task<(object? Viewer, string? Error, IList<string> Statuses)> OpenAsync(DiagramsStub diagrams)
    {
        var statuses = new List<string>();
        var status = new StatusService();
        var service = new DiagramService(new ExplorationStub(), diagrams, new StorageStub(), new FavoritesStub(), status);
        status.Changed += statuses.Add;
        var (diagram, error) = await service.GenerateAsync("Sales", new DiagramContent { Structure = new DatabaseStructure() }, new DiagramOptions());
        if (diagram is not null)
            error = await service.CreateViewerAsync("Sales", diagram);
        return (diagram?.Viewer, error, statuses);
    }

    internal class StorageStub : IDiagramStorage
    {
        public (string Path, string Diagram)? Saved { get; set; }
        public Exception? Error { get; set; }

        public Task SaveAsync(string path, string diagram)
        {
            Saved = (path, diagram);
            return Error is null ? Task.CompletedTask : Task.FromException(Error);
        }
    }

    internal class ExplorationStub : IDatabaseExplorationService
    {
        public IDatabaseStructure Structure { get; set; } = new DatabaseStructure();
        public IDatabaseStructure Neighborhood { get; set; } = new DatabaseStructure();
        public IList<string> Explored { get; set; } = [];
        public bool IsLarge { get; set; }
        public string? Error { get; set; }
        public IList<string> Visible { get; set; } = [];

        public Task<bool> IsLargeAsync(IDatabaseStructure structure) => Task.FromResult(IsLarge);

        public ColumnDisplayEnum DefaultColumns { get; set; }
        public IList<ColumnDisplayEnum> RequestedColumns { get; set; } = [];

        public Task<ColumnDisplayEnum> GetDefaultColumnDisplayAsync() => Task.FromResult(DefaultColumns);

        public Task<IDatabaseStructure> LoadStructureAsync(IDatabase database) =>
            Error is null ? Task.FromResult(Structure) : throw new InvalidOperationException(Error);

        private DatabaseExplorationService Rules { get; set; } = new(null!, new EntityFactory(), null!);

        public IExploration Start(ITable table) => Rules.Start(table);

        public IExploration Start(IList<ITable> tables) => Rules.Start(tables);

        public IList<ITable>? FindTables(IDependentObject source) => Rules.FindTables(source);

        public IDictionary<ITable, IList<IColumn>?> FindUsedColumns(IDependentObject source) => Rules.FindUsedColumns(source);

        public IDictionary<ITable, IList<ITableUser>> FindUsers(IDatabaseStructure structure) => Rules.FindUsers(structure);

        public IDictionary<ITable, string> GetTableIds(IDatabaseStructure structure) => Rules.GetTableIds(structure);

        public IExploration? Toggle(IDatabaseStructure structure, IExploration exploration, string tableId) =>
            Rules.Toggle(structure, exploration, tableId);

        public IExploration? ChangeTables(IDatabaseStructure structure, IExploration exploration, IList<ITable> startTables, IList<ITable> keptTables) =>
            Rules.ChangeTables(structure, exploration, startTables, keptTables);

        public IExploration? Renew(IDatabaseStructure structure, IExploration exploration) => Rules.Renew(structure, exploration);

        public IDiagramContent GetContent(IDatabaseStructure structure, IExploration? exploration, ColumnDisplayEnum columns,
            ISet<(string SchemaName, string TableName, string ColumnName)>? favorites,
            (IList<(string SchemaName, string TableName)> Tables, ISet<(string SchemaName, string TableName, string ColumnName)> FavoriteColumns)? perspective,
            IDependentObject? source)
        {
            RequestedColumns.Add(columns);
            if (exploration is null)
                return Rules.GetContent(structure, exploration, columns, favorites, perspective, source);

            Explored.Add(string.Join(' ', exploration.StartTables.Select(table => table.Name)));
            var content = Rules.GetContent(structure, exploration, columns, favorites, perspective, source);
            Visible = content.TableIds.Keys.Select(table => table.Name).Order().ToList();
            content.Structure = Neighborhood;
            return content;
        }
    }

    internal class FavoritesStub : IFavoriteService
    {
        public ISet<(string SchemaName, string TableName, string ColumnName)> Saved { get; set; } = new HashSet<(string SchemaName, string TableName, string ColumnName)>();
        public string? Error { get; set; }
        public Task Saving { get; set; } = Task.CompletedTask;

        public Task<ISet<(string SchemaName, string TableName, string ColumnName)>> GetAllAsync(IDatabase database) =>
            Error is null ? Task.FromResult<ISet<(string SchemaName, string TableName, string ColumnName)>>(Saved.ToHashSet()) : throw new InvalidOperationException(Error);

        public async Task SaveAsync(IDatabase database, (string SchemaName, string TableName, string ColumnName) column, bool isFavorite)
        {
            await Saving;
            if (Error is not null)
                throw new InvalidOperationException(Error);

            Assert.True(isFavorite ? Saved.Add(column) : Saved.Remove(column));
        }
    }

    internal class DiagramsStub : IDatabaseDiagramService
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
}
