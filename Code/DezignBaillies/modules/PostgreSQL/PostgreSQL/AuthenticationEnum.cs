namespace PostgreSQL;

public enum AuthenticationEnum
{
    Password,
    PasswordFile,

    // SSPI or Kerberos.
    Windows,

    // The server accepts a client certificate, or trusts this computer.
    NoPassword
}
