using System.Security.Cryptography;
using System.Text;
using DezignBaillies.Contracts.CrossCutting;

namespace PersistenceSqlite.Protection;

/// <summary>
/// Encrypts the texts of one analysis with its own key. Only the key is protected for the user, because Windows is too slow for thousands of small texts.
/// </summary>
internal sealed class SqlTextCipher : IDisposable
{
    private static int KeySize { get; set; } = 32;
    private static int NonceSize { get; set; } = AesGcm.NonceByteSizes.MaxSize;
    private static int TagSize { get; set; } = AesGcm.TagByteSizes.MaxSize;

    // Null when this user cannot read the key.
    private AesGcm? _cipher;

    private SqlTextCipher(byte[]? key)
    {
        _cipher = key is null ? null : new AesGcm(key, TagSize);
    }

    internal static SqlTextCipher Create(ITextProtection protection, out string protectedKey)
    {
        var key = RandomNumberGenerator.GetBytes(KeySize);
        protectedKey = protection.Protect(Convert.ToBase64String(key));
        return new SqlTextCipher(key);
    }

    internal static SqlTextCipher Open(ITextProtection protection, string? protectedKey) =>
        new(protectedKey is not null && protection.Unprotect(protectedKey) is { } key ? Convert.FromBase64String(key) : null);

    public void Dispose() => _cipher?.Dispose();

    internal string Encrypt(string text)
    {
        var clear = Encoding.UTF8.GetBytes(text);
        var result = new byte[NonceSize + TagSize + clear.Length];
        var nonce = result.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce);
        _cipher!.Encrypt(nonce, clear, result.AsSpan(NonceSize + TagSize), result.AsSpan(NonceSize, TagSize));
        return Convert.ToBase64String(result);
    }

    /// <returns>Null when the text cannot be read.</returns>
    internal string? Decrypt(string text)
    {
        if (_cipher is null)
            return null;

        try
        {
            var source = Convert.FromBase64String(text);
            if (source.Length < NonceSize + TagSize)
                return null;

            var clear = new byte[source.Length - NonceSize - TagSize];
            _cipher.Decrypt(source.AsSpan(0, NonceSize), source.AsSpan(NonceSize + TagSize), source.AsSpan(NonceSize, TagSize), clear);
            return Encoding.UTF8.GetString(clear);
        }
        catch (Exception error) when (error is CryptographicException or FormatException)
        {
            return null;
        }
    }
}
