using System.Text;
using System.IO;
using DezignBaillies.Application.Diagrams;
using DezignBaillies.Application.Structure;
using DezignBaillies.Services;
using TestSupport;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DiagramServiceTests
{
    [Fact]
    public async Task ViewerIsReturnedAndProgressIsShown()
    {
        var diagrams = new DatabaseDiagramServiceStub();
        var (viewer, error, statuses) = await OpenAsync(diagrams);
        Assert.Same(diagrams.Viewer, viewer);
        Assert.Null(error);
        Assert.Equal(["Generating diagram for \"Sales\"...", "Diagram for \"Sales\" generated."], statuses);
    }

    [Fact]
    public async Task FailureReturnsItsReason()
    {
        var (viewer, error, statuses) = await OpenAsync(new DatabaseDiagramServiceStub { Error = "No viewer." });
        Assert.Null(viewer);
        Assert.Equal("No viewer.", error);
        Assert.Equal("Diagram for \"Sales\" failed.", statuses[^1]);
    }

    [Fact]
    public async Task FailureOfTheViewerReturnsItsReason()
    {
        var (viewer, error, statuses) = await OpenAsync(new DatabaseDiagramServiceStub { ViewerError = "No browser." });
        Assert.Null(viewer);
        Assert.Equal("No browser.", error);
        Assert.Equal("Diagram for \"Sales\" failed.", statuses[^1]);
    }

    [Fact]
    public async Task TextIsSavedUnchangedAndTheFileNameIsShown()
    {
        var storage = new TextFileStorageStub();
        var (error, statuses) = await SaveAsync(storage);
        Assert.Null(error);
        Assert.Equal(("C:\\Diagrams\\Sales.mmd", "text\n", new UTF8Encoding(false)), storage.Saved);
        Assert.Equal(["Diagram saved to \"Sales.mmd\"."], statuses);
    }

    [Fact]
    public async Task FailedWritingReturnsItsReason()
    {
        var (error, statuses) = await SaveAsync(new TextFileStorageStub { Error = new IOException("The disk is full.") });
        Assert.Equal("The disk is full.", error);
        Assert.Empty(statuses);

        (error, _) = await SaveAsync(new TextFileStorageStub { Error = new UnauthorizedAccessException("Access to 'Sales.tmp' is denied.") });
        Assert.Equal("Access to this file or folder is denied.", error);
    }

    private static async Task<(string? Error, IList<string> Statuses)> SaveAsync(TextFileStorageStub storage)
    {
        var statuses = new List<string>();
        var status = new StatusService();
        var service = new DiagramService(new DatabaseStructureServiceStub(), new DatabaseExplorationServiceStub(), new DatabaseDiagramServiceStub(), storage, new FavoriteServiceStub(), status);
        status.Changed += statuses.Add;
        return (await service.SaveAsync(new DatabaseDiagram { Text = "text\n" }, "C:\\Diagrams\\Sales.mmd"), statuses);
    }

    private static async Task<(object? Viewer, string? Error, IList<string> Statuses)> OpenAsync(DatabaseDiagramServiceStub diagrams)
    {
        var statuses = new List<string>();
        var status = new StatusService();
        var service = new DiagramService(new DatabaseStructureServiceStub(), new DatabaseExplorationServiceStub(), diagrams, new TextFileStorageStub(), new FavoriteServiceStub(), status);
        status.Changed += statuses.Add;
        var (diagram, error) = await service.GenerateAsync("Sales", new DiagramContent { Structure = new DatabaseStructure() }, new DiagramOptions());
        if (diagram is not null)
            error = await service.CreateViewerAsync("Sales", diagram);
        return (diagram?.Viewer, error, statuses);
    }
}
