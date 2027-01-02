namespace ExportToFile.Documentation.Html;

/// <summary>One object in the page. Its texts are not protected yet.</summary>
internal class HtmlObjectDto
{
    /// <summary>A number, so a name never becomes an address.</summary>
    public required string Id { get; set; }
    public required string Name { get; set; }
    public required string DatabaseObjectType { get; set; }
    public string ColumnTitle { get; set; } = "";
    public string ColumnCountText { get; set; } = "";
    public IList<(string Name, string DataType, string Rules, bool IsKey)> Columns { get; set; } = [];
    public IList<(string Name, string Value)> Properties { get; set; } = [];
    public IList<string> Notices { get; set; } = [];
    public IList<(string Title, IList<(string TargetId, string TargetName, string Explanation)> Links)> LinkLists { get; set; } = [];
    public string DetailSummary { get; set; } = "";
    public IList<(string Category, string Name, string Explanation)> Details { get; set; } = [];
    public string SqlText { get; set; } = "";
}
