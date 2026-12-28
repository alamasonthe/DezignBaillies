namespace SqlServer;

public class ConnectionSettings
{
    public string Server { get; set; } = string.Empty;
    public string Database { get; set; } = string.Empty;

    public AuthenticationEnum Authentication { get; set; } = AuthenticationEnum.Windows;
    public string UserName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;

    public EncryptionEnum Encryption { get; set; } = EncryptionEnum.Mandatory;
    public bool TrustServerCertificate { get; set; }
    public string HostNameInCertificate { get; set; } = string.Empty;
    public string ServerCertificatePath { get; set; } = string.Empty;

    // In seconds.
    public int ConnectTimeout { get; set; } = 15;
    public int CommandTimeout { get; set; } = 120;

    public bool ReadOnlyIntent { get; set; }
    public string FailoverPartner { get; set; } = string.Empty;

    /// <summary>Other properties, written as in a connection string.</summary>
    public string AdditionalProperties { get; set; } = string.Empty;
}
