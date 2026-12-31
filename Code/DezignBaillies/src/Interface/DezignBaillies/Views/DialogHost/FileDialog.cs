using System.IO;
using DezignBaillies.Services;
using Microsoft.Win32;

namespace DezignBaillies.Views.DialogHost;

/// <summary>The file windows of Windows.</summary>
public class FileDialog : IFileDialog
{
    public string? ChooseFileToSave(string title, string filter, string name, string extension, bool isReplacementAsked)
    {
        var picker = new SaveFileDialog
        {
            Title = title,
            Filter = filter,
            DefaultExt = extension,
            FileName = name,
            OverwritePrompt = isReplacementAsked
        };
        return picker.ShowDialog(DialogOwner.Find()) == true ? picker.FileName : null;
    }

    public string? ChooseFolder(string title)
    {
        var picker = new OpenFolderDialog { Title = title };
        return picker.ShowDialog(DialogOwner.Find()) == true ? picker.FolderName : null;
    }

    public string? ChooseDatabaseFile(string path, string? folder)
    {
        path = Environment.ExpandEnvironmentVariables(path.Trim());
        var picker = new OpenFileDialog
        {
            Title = "Choose database location",
            Filter = "Database files (*.db)|*.db|All files (*.*)|*.*",
            DefaultExt = ".db",
            CheckFileExists = false,
            FileName = Path.GetFileName(path)
        };
        if (folder is not null)
            picker.InitialDirectory = folder;

        return picker.ShowDialog(DialogOwner.Find()) == true ? picker.FileName : null;
    }
}
