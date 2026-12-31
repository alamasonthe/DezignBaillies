using DezignBaillies.Contracts.Export;

namespace DezignBaillies.Dtos;

/// <summary>A format that the user can choose in the menu of the export.</summary>
public class ExportFormatDto
{
    public ExportFormatEnum Format { get; set; }
    public string Name { get; set; } = "";

    /// <summary>Without a dot.</summary>
    public string FileExtension { get; set; } = "";

    /// <summary>Whether the user chooses a folder instead of a file.</summary>
    public bool HasSeveralFiles { get; set; }
}
