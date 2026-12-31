namespace DezignBaillies.Contracts.Persistence;

/// <summary>Tells what already exists at a path chosen by the user.</summary>
public interface IPathService
{
    bool FileExists(string path);

    bool FolderExists(string path);

    /// <summary>Whether the folder exists and is not empty.</summary>
    bool FolderHasContent(string path);
}
