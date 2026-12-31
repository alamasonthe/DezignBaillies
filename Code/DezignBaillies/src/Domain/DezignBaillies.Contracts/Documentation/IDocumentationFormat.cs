namespace DezignBaillies.Contracts.Documentation;

/// <summary>Writes the documentation of a database in one format. Each format is a service of the infrastructure, and the screen proposes all of them.</summary>
public interface IDocumentationFormat
{
    /// <summary>For example "HTML".</summary>
    string Name { get; set; }

    /// <summary>Extension of the only file, without a dot. Null when the format needs a folder with several files.</summary>
    string? FileExtension { get; set; }

    /// <summary>Creates the text of each file. Nothing is written on the disk.</summary>
    /// <returns>Each path starts from the exported folder. The name of an only file is a proposal.</returns>
    IList<(string RelativePath, string Text)> CreateFiles(IDatabaseDocumentation documentation);
}
