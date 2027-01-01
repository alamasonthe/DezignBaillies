using System.IO;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Export;

namespace DezignBaillies.Services;

public class ConnectionExportService(IDatabaseService databases, IExportService exports, IFileDialog files,
    IMessageDialog messages, StatusService status)
{
    public Task ExportAsync(IDatabase database) =>
        SaveAsync([database], "Export connection", FilePathService.GetFileName(database.Name, "connection.json"));

    public async Task ExportAllAsync()
    {
        var title = "Export all connections";
        IList<IDatabase> saved;
        try
        {
            saved = await Task.Run(databases.GetAllAsync);
        }
        catch (Exception)
        {
            messages.ShowError(title, "The saved connections could not be loaded.");
            return;
        }

        if (saved.Count == 0)
        {
            messages.ShowMessage(title, "There are no saved connections to export.");
            return;
        }

        await SaveAsync(saved, title, "DezignBaillies.connections.json");
    }

    private async Task SaveAsync(IList<IDatabase> source, string title, string name)
    {
        try
        {
            var path = files.ChooseFileToSave(title, FilePathService.GetFilter("JSON file", "json"), name, "json");
            if (path is null)
                return;

            var question = source.Count == 1
                ? $"Export the connection for \"{source[0].Name}\"?"
                : $"Export all {source.Count} saved connections?";
            if (!messages.Confirm(title, question + "\n\nPasswords will be saved in plain text. Anyone with access to the file can read them.", "Export"))
                return;

            status.Show("Exporting connections...");
            if (!await Task.Run(() => exports.ExportAsync(source, ExportFormatEnum.Json, path)))
            {
                ShowFailure(title, "JSON export is unavailable for connections.");
                return;
            }

            status.Show($"Connection settings exported to \"{Path.GetFileName(path)}\".");
        }
        catch (InvalidDataException error)
        {
            ShowFailure(title, error.Message);
        }
        catch (UnauthorizedAccessException)
        {
            ShowFailure(title, "Access to this file or folder is denied.");
        }
        catch (IOException error)
        {
            ShowFailure(title, error.Message);
        }
    }

    private void ShowFailure(string title, string message)
    {
        status.Show("Connection export failed.");
        messages.ShowError(title, message);
    }
}
