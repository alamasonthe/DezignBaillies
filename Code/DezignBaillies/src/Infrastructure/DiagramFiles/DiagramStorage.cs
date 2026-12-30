using System.Text;
using DezignBaillies.Contracts.Persistence;

namespace DiagramFiles;

public class DiagramStorage : IDiagramStorage
{
    public Task SaveAsync(string path, string diagram) => FileWriter.WriteAsync(path, diagram, new UTF8Encoding(false));
}
