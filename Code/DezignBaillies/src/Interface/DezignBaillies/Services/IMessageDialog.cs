namespace DezignBaillies.Services;

/// <summary>Informs the user or asks for a confirmation, without knowing any window. The views implement it.</summary>
public interface IMessageDialog
{
    void ShowMessage(string title, string message);

    void ShowWarning(string title, string message);

    void ShowError(string title, string message);

    /// <summary>Asks before something is lost, so the Enter key cancels.</summary>
    /// <param name="acceptText">Name of the action that the user accepts.</param>
    /// <returns>Whether the user accepts.</returns>
    bool Confirm(string title, string message, string acceptText);
}
