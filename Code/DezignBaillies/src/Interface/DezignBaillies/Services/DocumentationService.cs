using System.IO;
using DezignBaillies.Adapters;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Documentation;
using DezignBaillies.Contracts.Export;
using DezignBaillies.Contracts.Persistence;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.Dtos;

namespace DezignBaillies.Services;

/// <summary>Gathers the documentation of a database, and exports it in the format that the user chooses.</summary>
public class DocumentationService(IDatabaseDocumentationService documentations, IExportService exports, IPathService paths, IContributionCatalog catalog, StatusService status)
{
    public IDatabaseDocumentation Create(IDatabase database, IDatabaseStructure structure) => documentations.Create(database,
        database.ConnectionSettings is { } settings ? DatabaseAnalysisAdapter.GetLabel(catalog, settings.ContributionId) : null, structure);

    /// <param name="path">The file or the folder that the user chose.</param>
    /// <param name="confirmReplacement">Asked when the file exists or when the folder already contains files. Nothing is written when it returns false.</param>
    /// <returns>The reason of the failure, or null when all the files are written or when the user refuses.</returns>
    public async Task<string?> ExportAsync(ExportFormatDto format, IDatabaseDocumentation documentation, string path, Func<bool> confirmReplacement)
    {
        try
        {
            if ((paths.FileExists(path) || paths.FolderHasContent(path)) && !confirmReplacement())
                return null;

            status.Show("Exporting the documentation...");
            if (!await Task.Run(() => exports.ExportAsync(documentation, format.Format, path)))
            {
                status.Show("The export of the documentation failed.");
                return $"The {format.Name} format is not available for the documentation.";
            }
            status.Show($"Documentation exported to \"{Path.GetFileName(path)}\".");
            return null;
        }
        catch (Exception error) when (error is UnauthorizedAccessException or IOException)
        {
            status.Show("The export of the documentation failed.");
            return error is UnauthorizedAccessException ? "Access to this file or folder is denied." : error.Message;
        }
    }
}
