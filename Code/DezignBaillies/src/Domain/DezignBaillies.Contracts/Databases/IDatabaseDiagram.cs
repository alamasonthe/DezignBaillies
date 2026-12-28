namespace DezignBaillies.Contracts.Databases;

/// <summary>A generated diagram, with the format of its text and the viewer that shows it.</summary>
public interface IDatabaseDiagram
{
    string Text { get; set; }
    string Format { get; set; }

    /// <summary>Extension of the files of this format, without a dot.</summary>
    string FileExtension { get; set; }

    /// <summary>The object to show in the interface, or null before its creation. It comes from a module.</summary>
    object? Viewer { get; set; }
}
