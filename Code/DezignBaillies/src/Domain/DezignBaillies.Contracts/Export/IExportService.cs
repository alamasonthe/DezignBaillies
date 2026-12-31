namespace DezignBaillies.Contracts.Export;

/// <summary>Saves any object of the domain in a file, or in a folder when the format needs several files.</summary>
public interface IExportService
{
    /// <summary>A failure of the writing is an exception.</summary>
    /// <param name="path">Path of the file or of the folder. A missing folder is created.</param>
    /// <returns>True when the object is saved. False when no export exists for this type of object in this format.</returns>
    Task<bool> ExportAsync<T>(T source, ExportFormatEnum format, string path);
}
