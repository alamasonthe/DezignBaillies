namespace DezignBaillies.Services;

/// <summary>What a screen can ask or tell the user, without knowing any window. The views implement it.</summary>
public interface IDialogService
{
    void ShowMessage(string title, string message);

    void ShowWarning(string title, string message);

    void ShowError(string title, string message);

    /// <summary>Asks before something is lost, so the Enter key cancels.</summary>
    /// <param name="acceptText">Name of the action that the user accepts.</param>
    /// <returns>Whether the user accepts.</returns>
    bool Confirm(string title, string message, string acceptText);

    /// <param name="filter">Types of files, as Windows expects them.</param>
    /// <param name="name">Proposed name, with its extension.</param>
    /// <returns>The file chosen by the user, or null.</returns>
    string? ChooseFileToSave(string title, string filter, string name, string extension);

    /// <param name="path">The present path of the database of the application.</param>
    /// <returns>The file chosen by the user, or null.</returns>
    string? ChooseDatabaseFile(string path);
}
