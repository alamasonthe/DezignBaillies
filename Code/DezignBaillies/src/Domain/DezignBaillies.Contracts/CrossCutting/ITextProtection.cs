namespace DezignBaillies.Contracts.CrossCutting;

/// <summary>Makes a text unreadable for other users, so that it can be saved.</summary>
public interface ITextProtection
{
    string Protect(string text);

    /// <returns>The original text, or null when it was protected by another user or on another computer.</returns>
    string? Unprotect(string protectedText);
}
