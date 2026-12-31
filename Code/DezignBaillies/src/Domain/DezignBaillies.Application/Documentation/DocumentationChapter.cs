using DezignBaillies.Contracts.Documentation;

namespace DezignBaillies.Application.Documentation;

public class DocumentationChapter : IDocumentationChapter
{
    public required string Title { get; set; }
    public IList<IObjectSheet> Sheets { get; set; } = [];
}
