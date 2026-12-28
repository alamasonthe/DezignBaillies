namespace SqlServer;

public static class AuthenticationExtensions
{
    public static bool UsesUserName(this AuthenticationEnum authentication) =>
        authentication is not AuthenticationEnum.Windows;

    public static bool RequiresUserName(this AuthenticationEnum authentication) =>
        authentication.UsesPassword();

    /// <summary>The password of a service principal is its client secret.</summary>
    public static bool UsesPassword(this AuthenticationEnum authentication) =>
        authentication is AuthenticationEnum.SqlLogin or AuthenticationEnum.EntraServicePrincipal;
}
