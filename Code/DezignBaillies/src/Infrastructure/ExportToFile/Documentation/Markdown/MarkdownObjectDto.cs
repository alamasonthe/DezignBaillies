namespace ExportToFile.Documentation.Markdown;

/// <summary>One object and its file. Its texts are not protected yet.</summary>
internal class MarkdownObjectDto
{
    /// <summary>The file, from the exported folder.</summary>
    public required string Path { get; set; }
    public required string Name { get; set; }
    public required string DatabaseObjectType { get; set; }
    public string ColumnTitle { get; set; } = "";
    public string ColumnCountText { get; set; } = "";
    public IList<(string Name, string DataType, string Rules, bool IsKey)> Columns { get; set; } = [];
    public IList<(string Name, string Value)> Properties { get; set; } = [];
    public IList<string> Notices { get; set; } = [];
    public IList<(string Title, IList<(string TargetPath, string TargetName, string Explanation)> Links)> LinkLists { get; set; } = [];
    public IList<(string Category, string Name, string Explanation)> Details { get; set; } = [];
    public string SqlText { get; set; } = "";
}
