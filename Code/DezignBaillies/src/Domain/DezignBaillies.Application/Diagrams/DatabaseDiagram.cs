using DezignBaillies.Contracts.Diagrams;

namespace DezignBaillies.Application.Diagrams;

public class DatabaseDiagram : IDatabaseDiagram
{
    public string Text { get; set; } = string.Empty;
    public string Format { get; set; } = string.Empty;
    public string FileExtension { get; set; } = string.Empty;
    public object? Viewer { get; set; }
}
