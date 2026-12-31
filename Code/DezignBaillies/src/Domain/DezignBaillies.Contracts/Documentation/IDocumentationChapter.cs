namespace DezignBaillies.Contracts.Documentation;

/// <summary>All the objects of one kind.</summary>
public interface IDocumentationChapter
{
    /// <summary>For example "Tables".</summary>
    string Title { get; set; }

    /// <summary>In the order of their names.</summary>
    IList<IObjectSheet> Sheets { get; set; }
}
