namespace DezignBaillies.Services;

/// <summary>Asks the user for a file or a folder, without knowing any window. The views implement it.</summary>
public interface IFileDialog
{
    /// <param name="filter">Types of files, as Windows expects them.</param>
    /// <param name="name">Proposed name, with its extension.</param>
    /// <returns>The file chosen by the user, or null.</returns>
    string? ChooseFileToSave(string title, string filter, string name, string extension, bool isReplacementAsked = true);

    /// <returns>The folder chosen by the user, or null.</returns>
    string? ChooseFolder(string title);

    /// <param name="path">The present path of the database of the application.</param>
    /// <param name="folder">The folder shown first, or null for the one that Windows proposes.</param>
    /// <returns>The file chosen by the user, or null.</returns>
    string? ChooseDatabaseFile(string path, string? folder);
}
