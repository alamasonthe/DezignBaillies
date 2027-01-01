using System.IO;
using Microsoft.Web.WebView2.Core;

namespace MermaidWPF;

/// <summary>Web browser whose page is limited to the files of this module and cannot reach the internet.</summary>
internal static class OfflineBrowser
{
    // Browsers reserve ".invalid": this host can never exist on the internet.
    private static string Host { get; set; } = "mermaid-viewer.invalid";

    internal static string Address { get; set; } = $"https://{Host}/";

    internal static string DataFolder { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DezignBaillies", "MermaidWPF");

    internal static async Task<CoreWebView2Environment> CreateEnvironmentAsync()
    {
        var options = new CoreWebView2EnvironmentOptions
        {
            // The page cannot resolve any name or address, even if it gets around the other restrictions.
            AdditionalBrowserArguments = "--host-resolver-rules=\"MAP * ~NOTFOUND\" --disable-background-networking"
        };

        try
        {
            return await CoreWebView2Environment.CreateAsync(null, DataFolder, options);
        }
        catch (WebView2RuntimeNotFoundException error)
        {
            throw new InvalidOperationException("The Microsoft Edge WebView2 Runtime is not installed.", error);
        }
    }

    internal static void Restrict(CoreWebView2 browser)
    {
        var settings = browser.Settings;
        settings.AreBrowserAcceleratorKeysEnabled = false;
        settings.AreDefaultContextMenusEnabled = false;
        settings.AreDevToolsEnabled = false;
        settings.AreHostObjectsAllowed = false;
        settings.IsReputationCheckingRequired = false;
        settings.IsStatusBarEnabled = false;
        settings.IsZoomControlEnabled = false;

        browser.NavigationStarting += (_, e) => e.Cancel = e.Uri != Address + "index.html";
        browser.FrameNavigationStarting += (_, e) => e.Cancel = true;
        browser.NewWindowRequested += (_, e) => e.Handled = true;
        browser.DownloadStarting += (_, e) => e.Cancel = true;
        browser.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
        browser.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All,
            CoreWebView2WebResourceRequestSourceKinds.All);
        browser.WebResourceRequested += (_, e) =>
        {
            if (!IsLocal(e.Request.Uri))
                e.Response = browser.Environment.CreateWebResourceResponse(null, 403, "Forbidden", "");
        };

        // DenyCors: only the page itself may use the files.
        browser.SetVirtualHostNameToFolderMapping(Host,
            Path.Combine(Path.GetDirectoryName(typeof(OfflineBrowser).Assembly.Location)!, "Web"),
            CoreWebView2HostResourceAccessKind.DenyCors);
    }

    internal static bool IsLocal(string address) => address.StartsWith(Address, StringComparison.Ordinal);
}
