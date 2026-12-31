namespace DezignBaillies.Dtos;

/// <summary>The overview of the documentation of a database, with all its sheets.</summary>
public class DocumentationDto
{
    public required string DatabaseName { get; set; }

    /// <summary>For example "SQL Server, 312 tables, 82 views".</summary>
    public required string Summary { get; set; }

    /// <summary>What is perhaps missing in the documentation.</summary>
    public IList<string> Notices { get; set; } = [];

    /// <summary>The types of objects that the database does not contain. Empty when there are none.</summary>
    public string AbsentText { get; set; } = "";

    public IList<(string Title, IList<DocumentedObjectDto> Sheets)> Chapters { get; set; } = [];
}
