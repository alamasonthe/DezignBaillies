namespace ExportToFile.Documentation.Html;

/// <summary>What the page shows. Its texts are not protected yet.</summary>
internal class HtmlPageDto
{
    public required string DatabaseName { get; set; }
    public required string Summary { get; set; }
    public string? AnalysisText { get; set; }
    public string AbsentText { get; set; } = "";
    public IList<string> Notices { get; set; } = [];
    public IList<(string Title, IList<HtmlObjectDto> Objects)> Chapters { get; set; } = [];
}
