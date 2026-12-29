namespace PostgreSQL;

public enum EncryptionEnum
{
    Disable,

    // Encrypted only if the server supports it.
    Prefer,

    // Always encrypted, but the identity of the server is not checked.
    Require,

    // The certificate must come from a trusted authority. Its server name is not checked.
    VerifyCa,
    VerifyFull
}
