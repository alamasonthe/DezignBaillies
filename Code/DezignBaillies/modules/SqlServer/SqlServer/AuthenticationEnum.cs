namespace SqlServer;

public enum AuthenticationEnum
{
    Windows,
    SqlLogin,
    EntraInteractive,
    EntraIntegrated,
    EntraServicePrincipal,
    EntraManagedIdentity,
    EntraWorkloadIdentity,
    EntraDefault
}
