using AIBrowser.Core.Enums;
using AIBrowser.Core.Interfaces;
using AIBrowser.Shared.Constants;
using Microsoft.Web.WebView2.Core;

namespace AIBrowser.Browser.Permissions;

public sealed class BrowserPermissionManager
{
    private readonly ISettingsService _settings;

    public BrowserPermissionManager(ISettingsService settings) => _settings = settings;

    public BrowserPermissionKind MapKind(CoreWebView2PermissionKind kind) => kind switch
    {
        CoreWebView2PermissionKind.Microphone => BrowserPermissionKind.Microphone,
        CoreWebView2PermissionKind.Camera => BrowserPermissionKind.Camera,
        CoreWebView2PermissionKind.Geolocation => BrowserPermissionKind.Geolocation,
        CoreWebView2PermissionKind.Notifications => BrowserPermissionKind.Notifications,
        CoreWebView2PermissionKind.ClipboardRead => BrowserPermissionKind.ClipboardRead,
        CoreWebView2PermissionKind.Autoplay => BrowserPermissionKind.Autoplay,
        CoreWebView2PermissionKind.MidiSystemExclusiveMessages => BrowserPermissionKind.MidiSysex,
        _ => BrowserPermissionKind.Unknown
    };

    /// <summary>
    /// Security-first default: microphone, camera, geolocation, notifications, and clipboard are denied unless explicitly enabled.
    /// </summary>
    public PermissionDecision Evaluate(BrowserPermissionKind kind) => kind switch
    {
        BrowserPermissionKind.Microphone => _settings.GetBool(SettingKeys.AllowMicrophone, false)
            ? PermissionDecision.Allow : PermissionDecision.Deny,
        BrowserPermissionKind.Camera => _settings.GetBool(SettingKeys.AllowCamera, false)
            ? PermissionDecision.Allow : PermissionDecision.Deny,
        BrowserPermissionKind.Geolocation => _settings.GetBool(SettingKeys.AllowGeolocation, false)
            ? PermissionDecision.Allow : PermissionDecision.Deny,
        BrowserPermissionKind.Notifications => _settings.GetBool(SettingKeys.AllowNotifications, false)
            ? PermissionDecision.Allow : PermissionDecision.Deny,
        BrowserPermissionKind.ClipboardRead => PermissionDecision.Deny,
        BrowserPermissionKind.MidiSysex => PermissionDecision.Deny,
        _ => PermissionDecision.Deny
    };

    public CoreWebView2PermissionState ToWebView2State(PermissionDecision decision) => decision switch
    {
        PermissionDecision.Allow => CoreWebView2PermissionState.Allow,
        PermissionDecision.Deny => CoreWebView2PermissionState.Deny,
        _ => CoreWebView2PermissionState.Default
    };
}
