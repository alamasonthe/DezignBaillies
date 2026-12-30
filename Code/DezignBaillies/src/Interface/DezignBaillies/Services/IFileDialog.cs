namespace DezignBaillies.Services;

/// <summary>Asks the user for a file, without knowing any window. The views implement it.</summary>
public interface IFileDialog
{
    /// <param name="filter">Types of files, as Windows expects them.</param>
    /// <param name="name">Proposed name, with its extension.</param>
    /// <returns>The file chosen by the user, or null.</returns>
    string? ChooseFileToSave(string title, string filter, string name, string extension);

    /// <param name="path">The present path of the database of the application.</param>
    /// <returns>The file chosen by the user, or null.</returns>
    string? ChooseDatabaseFile(string path);
}
