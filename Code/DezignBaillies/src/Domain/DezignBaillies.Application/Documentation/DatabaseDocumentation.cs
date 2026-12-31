using DezignBaillies.Contracts.Documentation;

namespace DezignBaillies.Application.Documentation;

public class DatabaseDocumentation : IDatabaseDocumentation
{
    public required string DatabaseName { get; set; }
    public required string Summary { get; set; }
    public string? AnalysisText { get; set; }
    public IList<string> Notices { get; set; } = [];
    public IList<IDocumentationChapter> Chapters { get; set; } = [];
    public string AbsentKindsText { get; set; } = "";
}
