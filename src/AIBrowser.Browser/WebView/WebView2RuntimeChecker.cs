using Microsoft.Web.WebView2.Core;

namespace AIBrowser.Browser.WebView;

public sealed record WebView2RuntimeStatus(
    bool IsInstalled,
    string? Version,
    string Message);

public static class WebView2RuntimeChecker
{
    public const string RuntimeDownloadUrl = "https://developer.microsoft.com/en-us/microsoft-edge/webview2/";

    public static WebView2RuntimeStatus Check()
    {
        try
        {
            string version = CoreWebView2Environment.GetAvailableBrowserVersionString();
            if (string.IsNullOrWhiteSpace(version))
            {
                return new WebView2RuntimeStatus(false, null, "Microsoft Edge WebView2 Runtime is not installed.");
            }

            return new WebView2RuntimeStatus(true, version, $"WebView2 Runtime {version} detected.");
        }
        catch (WebView2RuntimeNotFoundException)
        {
            return new WebView2RuntimeStatus(false, null, "Microsoft Edge WebView2 Runtime was not found. Please install it to enable web rendering.");
        }
        catch (Exception ex)
        {
            return new WebView2RuntimeStatus(false, null, $"Unable to verify WebView2 Runtime: {ex.Message}");
        }
    }
}
