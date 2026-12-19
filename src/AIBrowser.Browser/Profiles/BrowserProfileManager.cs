using System.IO;
using AIBrowser.Shared.Constants;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Core;

namespace AIBrowser.Browser.Profiles;

public sealed class BrowserProfileContext : IAsyncDisposable
{
    public string ProfileName { get; }
    public string UserDataFolder { get; }
    public bool IsPrivate { get; }
    public CoreWebView2Environment? Environment { get; private set; }

    public BrowserProfileContext(string profileName, string userDataFolder, bool isPrivate)
    {
        ProfileName = profileName;
        UserDataFolder = userDataFolder;
        IsPrivate = isPrivate;
    }

    public async Task<CoreWebView2Environment> EnsureEnvironmentAsync()
    {
        if (Environment is not null)
            return Environment;

        Directory.CreateDirectory(UserDataFolder);
        var options = new CoreWebView2EnvironmentOptions
        {
            AllowSingleSignOnUsingOSPrimaryAccount = false,
            AdditionalBrowserArguments = "--disable-background-networking --no-first-run"
        };

        Environment = await CoreWebView2Environment.CreateAsync(null, UserDataFolder, options);
        return Environment;
    }

    public ValueTask DisposeAsync()
    {
        Environment = null;
        return ValueTask.CompletedTask;
    }
}

public sealed class BrowserProfileManager
{
    private readonly ILogger<BrowserProfileManager> _logger;
    private readonly string _profilesRoot;
    private BrowserProfileContext? _defaultProfile;

    public BrowserProfileManager(ILogger<BrowserProfileManager> logger, string? profilesRoot = null)
    {
        _logger = logger;
        _profilesRoot = profilesRoot ?? AppConstants.ProfilesFolder;
    }

    public BrowserProfileContext GetDefaultProfile()
    {
        if (_defaultProfile is not null)
            return _defaultProfile;

        string folder = Path.Combine(_profilesRoot, "default");
        _defaultProfile = new BrowserProfileContext("Default", folder, false);
        return _defaultProfile;
    }

    public BrowserProfileContext CreatePrivateProfile()
    {
        string id = $"private-{Guid.NewGuid():N}";
        string folder = Path.Combine(_profilesRoot, id);
        Directory.CreateDirectory(folder);
        _logger.LogInformation("Created isolated private browsing profile {ProfileId}", id);
        return new BrowserProfileContext("Private", folder, true);
    }

    public void CleanupPrivateProfile(BrowserProfileContext profile)
    {
        if (!profile.IsPrivate)
            return;

        // Best-effort cleanup of ephemeral private browsing data directory
        try
        {
            if (Directory.Exists(profile.UserDataFolder))
            {
                Directory.Delete(profile.UserDataFolder, recursive: true);
                _logger.LogInformation("Cleaned up private profile directory.");
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Deferred private profile cleanup (some files may still be releasing handles).");
        }
    }

    public void CleanupStalePrivateProfiles()
    {
        try
        {
            if (!Directory.Exists(_profilesRoot))
                return;

            foreach (var dir in Directory.GetDirectories(_profilesRoot, "private-*"))
            {
                try { Directory.Delete(dir, true); } catch { /* ignore in-use private session */ }
            }
        }
        catch { /* ignore */ }
    }
}
