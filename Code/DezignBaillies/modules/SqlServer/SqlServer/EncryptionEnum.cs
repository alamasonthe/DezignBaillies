namespace SqlServer;

public enum EncryptionEnum
{
    // The login is always encrypted. The data is encrypted only if the server requires it.
    Optional,
    Mandatory,

    // The whole connection uses TLS. Requires SQL Server 2022 or later, or Azure SQL.
    Strict
}
