using System.IO;
using System.Text;
using DezignBaillies.Adapters;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Documentation;
using DezignBaillies.Contracts.Persistence;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Services;

/// <summary>Writes the documentation of a database for the screen, and exports it in the formats of the infrastructure.</summary>
public class DocumentationService(IDatabaseDocumentationService documentations, IEnumerable<IDocumentationFormat> formats, IFeatureCatalog catalog,
    ITextFileStorage files, StatusService status)
{
    public IList<IDocumentationFormat> Formats { get; set; } = formats.ToList();

    public IDatabaseDocumentation Create(IDatabase database, IDatabaseStructure structure) => documentations.Create(database,
        database.ConnectionSettings is { } settings ? DatabaseAnalysisAdapter.GetLabel(catalog, settings.ContributionId) : null, structure);

    /// <summary>Creates the texts without writing them, so the user can refuse to replace the files that exist.</summary>
    /// <param name="path">The file to write, or the folder that will contain all of them.</param>
    public Task<(IList<(string Path, string Text)> Files, int ExistingCount)> CreateFilesAsync(IDocumentationFormat format, IDatabaseDocumentation documentation, string path) =>
        Task.Run(() =>
        {
            IList<(string Path, string Text)> created = format.CreateFiles(documentation)
                .Select(file => (format.FileExtension is null ? Path.GetFullPath(Path.Combine(path, file.RelativePath)) : path, file.Text)).ToList();
            return (created, created.Count(file => files.Exists(file.Path)));
        });

    /// <returns>The reason of the failure, or null when all the files are written.</returns>
    public async Task<string?> SaveAsync(IList<(string Path, string Text)> documents, string path)
    {
        status.Show("Exporting the documentation...");
        try
        {
            await Task.Run(async () =>
            {
                foreach (var folder in documents.Select(file => Path.GetDirectoryName(file.Path)!).Distinct())
                    files.CreateFolder(folder);
                foreach (var file in documents)
                    await files.SaveAsync(file.Path, file.Text, new UTF8Encoding(false));
            });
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
