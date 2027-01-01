using DezignBaillies.Contracts.Export;
using ExportToFile.Connections.Json;
using ExportToFile.Documentation.Html;
using ExportToFile.Documentation.Markdown;

namespace ExportToFile;

/// <summary>Finds the export of an object in a format.</summary>
public class ExportService(TimeProvider time) : IExportService
{
    // A new type of object or a new format only adds its class here.
    private IList<object> Exports { get; set; } =
    [
        new HtmlDocumentationExport(time),
        new MarkdownDocumentationExport(time),
        new JsonConnectionsExport()
    ];

    public async Task<bool> ExportAsync<T>(T source, ExportFormatEnum format, string path)
    {
        if (Exports.OfType<IExport<T>>().FirstOrDefault(export => export.Format == format) is not { } found)
            return false;

        await found.SaveAsync(source, path);
        return true;
    }
}
