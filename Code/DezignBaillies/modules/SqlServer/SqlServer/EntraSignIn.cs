using Microsoft.Data.SqlClient;

namespace SqlServer;

public static class EntraSignIn
{
    /// <summary>Sets the window above which Windows shows the interactive sign-in, which fails without it.</summary>
    public static void SetWindow(Func<nint> getWindowHandle)
    {
        var provider = new ActiveDirectoryAuthenticationProvider();
        provider.SetParentActivityOrWindowFunc(() => getWindowHandle());
        SqlAuthenticationProvider.SetProvider(SqlAuthenticationMethod.ActiveDirectoryInteractive, provider);
    }
}
