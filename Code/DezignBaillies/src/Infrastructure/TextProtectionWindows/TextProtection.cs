using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using DezignBaillies.Contracts.CrossCutting;

namespace TextProtectionWindows;

// Windows keeps the key in the account of the user, so the application has no key to hide.
[SupportedOSPlatform("windows")]
public class TextProtection : ITextProtection
{
    public string Protect(string text)
    {
        return Convert.ToBase64String(
            ProtectedData.Protect(Encoding.UTF8.GetBytes(text), null, DataProtectionScope.CurrentUser));
    }

    public string? Unprotect(string protectedText)
    {
        try
        {
            return Encoding.UTF8.GetString(
                ProtectedData.Unprotect(Convert.FromBase64String(protectedText), null, DataProtectionScope.CurrentUser));
        }
        catch (Exception error) when (error is CryptographicException or FormatException)
        {
            return null;
        }
    }
}
