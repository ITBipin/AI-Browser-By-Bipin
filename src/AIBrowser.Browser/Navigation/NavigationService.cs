using AIBrowser.Core.Enums;
using AIBrowser.Core.Interfaces;
using AIBrowser.Core.Models;
using AIBrowser.Core.Security;
using AIBrowser.Shared.Constants;
using AIBrowser.Shared.DTOs;

namespace AIBrowser.Browser.Navigation;

public sealed class NavigationService
{
    private readonly ISettingsService _settings;

    public NavigationService(ISettingsService settings) => _settings = settings;

    public SearchEngineInfo GetActiveSearchEngine()
    {
        string id = _settings.Get(SettingKeys.SearchEngineId, AppConstants.DefaultSearchEngineId);
        string custom = _settings.Get(SettingKeys.CustomSearchUrl, string.Empty);
        return SearchEngineInfo.GetById(id, custom);
    }

    public string GetHomePage()
    {
        string home = _settings.Get(SettingKeys.HomePage, AppConstants.DefaultHomePage);
        return string.IsNullOrWhiteSpace(home) ? AppConstants.NewTabUrl : home;
    }

    public NavigationValidationResult ResolveInput(string? rawInput)
    {
        return UrlValidator.ValidateOrBuildSearch(rawInput, GetActiveSearchEngine());
    }

    public bool IsInternalPage(string? url) =>
        string.IsNullOrWhiteSpace(url) ||
        url.StartsWith("aibrowser://", StringComparison.OrdinalIgnoreCase) ||
        url.Equals("about:blank", StringComparison.OrdinalIgnoreCase);

    public SecurityState GetSecurityState(string? url) => UrlValidator.EvaluateSecurityState(url);
}
