using DezignBaillies.Application.Diagrams;
using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.Documentation;
using DezignBaillies.Application.Structure;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Documentation;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.Services;
using DezignBaillies.ViewModels;
using DezignBaillies.ViewModels.Workspace;
using Microsoft.Extensions.DependencyInjection;

namespace TestSupport;

/// <summary>Creates the page of a database with the factory of the application, and stubs that a test can replace.</summary>
public class WorkspaceSetup
{
    public StatusService Status { get; set; } = new();
    public DatabaseStructureServiceStub Structures { get; set; } = new();
    public DatabaseDiagramServiceStub Diagrams { get; set; } = new();
    public DiagramContentServiceStub Contents { get; set; } = new();
    public DefaultDisplayServiceStub Defaults { get; set; } = new();
    public PerspectiveStorageStub Perspectives { get; set; } = new();
    public FavoriteServiceStub Favorites { get; set; } = new();
    public DisplayModelStorageStub Models { get; set; } = new();
    public SqlExecutionServiceStub Executions { get; set; } = new();
    public TextFileStorageStub ExportedFiles { get; set; } = new();
    public IList<IDocumentationFormat> Formats { get; set; } = [];

    public ViewModelFactory CreateFactory(AnalysisService analysis) => new(new ServiceCollection()
        .AddSingleton(analysis)
        .AddSingleton(Status)
        .AddSingleton(TimeProvider.System)
        .AddSingleton(new DiagramService(Structures, Defaults, Diagrams, new TextFileStorageStub(), Favorites, Status))
        .AddSingleton(new ObjectContentService(new SyntaxServiceStub(), Executions, new LoggerStub()))
        .AddSingleton(new DocumentationService(new DatabaseDocumentationService(new ObjectDependencyService(), TimeProvider.System), Formats, new FeatureCatalog(), ExportedFiles, Status))
        .AddSingleton<IDatabaseExplorationService>(new DatabaseExplorationService())
        .AddSingleton<IDiagramContentService>(Contents)
        .AddSingleton<IObjectDependencyService>(new ObjectDependencyService())
        .AddSingleton<IPerspectiveService>(new PerspectiveServiceStub(Perspectives))
        .AddSingleton<IDisplayModelService>(Models.CreateService())
        .BuildServiceProvider(), new PanelsViewModel(), new SyntaxServiceStub());

    public WorkspaceViewModel Create(IDatabase database, bool isAnalyzed, AnalysisService analysis) =>
        CreateFactory(analysis).CreateWorkspace(database, isAnalyzed);
}
