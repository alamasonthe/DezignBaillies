namespace ExportToFile.Documentation.Markdown;

/// <summary>What the index shows, with all the objects. Its texts are not protected yet.</summary>
internal class MarkdownIndexDto
{
    public required string DatabaseName { get; set; }
    public required string Summary { get; set; }
    public string? AnalysisText { get; set; }
    public string AbsentText { get; set; } = "";
    public IList<string> Notices { get; set; } = [];
    public IList<(string Title, IList<MarkdownObjectDto> Objects)> Chapters { get; set; } = [];
}
