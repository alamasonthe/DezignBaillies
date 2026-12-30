using System.IO;
using DezignBaillies.Contracts.Persistence;

namespace TestSupport;

public class DiagramStorageStub : IDiagramStorage
{
    public (string Path, string Diagram)? Saved { get; set; }
    public Exception? Error { get; set; }

    public Task SaveAsync(string path, string diagram)
    {
        Saved = (path, diagram);
        return Error is null ? Task.CompletedTask : Task.FromException(Error);
    }
}
