namespace DezignBaillies.Contracts.Documentation;

/// <summary>What the documentation of a database says, without any format. The screen and the exported files show the same one.</summary>
public interface IDatabaseDocumentation
{
    string DatabaseName { get; set; }

    /// <summary>For example "SQL Server, 312 tables, 82 views".</summary>
    string Summary { get; set; }

    /// <summary>When the structure was read, or null when it is not known.</summary>
    string? AnalysisText { get; set; }

    /// <summary>What is perhaps missing in the documentation.</summary>
    IList<string> Notices { get; set; }

    /// <summary>One chapter for each kind of objects that the database contains.</summary>
    IList<IDocumentationChapter> Chapters { get; set; }

    /// <summary>The kinds without object, for example "None in this database: synonyms, types". Empty when there are none. A kind that was not entirely read is in the notices instead.</summary>
    string AbsentKindsText { get; set; }
}
