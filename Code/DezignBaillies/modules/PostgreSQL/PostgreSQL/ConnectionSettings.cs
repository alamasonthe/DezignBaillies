namespace PostgreSQL;

public class ConnectionSettings
{
    public string Server { get; set; } = string.Empty;
    public int Port { get; set; } = 5432;
    public string Database { get; set; } = string.Empty;

    public AuthenticationEnum Authentication { get; set; } = AuthenticationEnum.Password;
    public string UserName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;

    /// <summary>Empty for the default file of PostgreSQL.</summary>
    public string PasswordFilePath { get; set; } = string.Empty;

    public EncryptionEnum Encryption { get; set; } = EncryptionEnum.VerifyFull;

    /// <summary>Empty to use the authorities trusted by Windows.</summary>
    public string RootCertificatePath { get; set; } = string.Empty;
    public string ClientCertificatePath { get; set; } = string.Empty;
    public string ClientKeyPath { get; set; } = string.Empty;
    public string ClientKeyPassword { get; set; } = string.Empty;

    // In seconds.
    public int ConnectTimeout { get; set; } = 15;
    public int CommandTimeout { get; set; } = 120;

    /// <summary>Other properties, written as in a connection string.</summary>
    public string AdditionalProperties { get; set; } = string.Empty;
}
