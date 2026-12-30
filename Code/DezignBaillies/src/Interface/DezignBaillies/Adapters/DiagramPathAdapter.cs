using System.Windows;
using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Adapters;

public static class DiagramPathAdapter
{
    /// <returns>The file chosen by the user, or null.</returns>
    public static string? Browse(Window owner, string diagramName, IDatabaseDiagram diagram) =>
        FilePathAdapter.Browse(owner, "Save diagram", $"{diagram.Format} diagram", diagramName, diagram.FileExtension);

    public static string GetFilter(IDatabaseDiagram diagram) =>
        FilePathAdapter.GetFilter($"{diagram.Format} diagram", diagram.FileExtension);

    public static string GetFileName(string diagramName, IDatabaseDiagram diagram) => FilePathAdapter.GetFileName(diagramName, diagram.FileExtension);
}
