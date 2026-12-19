using System.ComponentModel;
using System.Runtime.CompilerServices;
using AIBrowser.Core.Enums;
using AIBrowser.Shared.Constants;

namespace AIBrowser.Browser.Tabs;

/// <summary>
/// Represents a single independent browser tab state.
/// </summary>
public sealed class BrowserTabState : INotifyPropertyChanged
{
    private string _title = "New Tab";
    private string _url = AppConstants.NewTabUrl;
    private string? _faviconUrl;
    private bool _isLoading;
    private bool _isActive;
    private bool _canGoBack;
    private bool _canGoForward;
    private bool _isBookmarked;
    private double _zoomFactor = 1.0;
    private SecurityState _securityState = SecurityState.Internal;
    private string? _errorMessage;
    private bool _isSelectedForResearch;

    public string TabId { get; } = Guid.NewGuid().ToString("N")[..12];
    public bool IsPrivate { get; }

    public BrowserTabState(bool isPrivate = false, string? initialUrl = null)
    {
        IsPrivate = isPrivate;
        _url = string.IsNullOrWhiteSpace(initialUrl) ? AppConstants.NewTabUrl : initialUrl;
        _title = IsInternalUrl(_url) ? "New Tab" : _url;
    }

    public string Title
    {
        get => _title;
        set => SetField(ref _title, string.IsNullOrWhiteSpace(value) ? "New Tab" : value);
    }

    public string Url
    {
        get => _url;
        set
        {
            if (SetField(ref _url, value))
                OnPropertyChanged(nameof(IsInternalPage));
        }
    }

    public string? FaviconUrl { get => _faviconUrl; set => SetField(ref _faviconUrl, value); }
    public bool IsLoading { get => _isLoading; set => SetField(ref _isLoading, value); }
    public bool IsActive { get => _isActive; set => SetField(ref _isActive, value); }
    public bool CanGoBack { get => _canGoBack; set => SetField(ref _canGoBack, value); }
    public bool CanGoForward { get => _canGoForward; set => SetField(ref _canGoForward, value); }
    public bool IsBookmarked { get => _isBookmarked; set => SetField(ref _isBookmarked, value); }
    public double ZoomFactor { get => _zoomFactor; set => SetField(ref _zoomFactor, Math.Clamp(value, 0.25, 3.0)); }
    public SecurityState SecurityState { get => _securityState; set => SetField(ref _securityState, value); }
    public string? ErrorMessage { get => _errorMessage; set => SetField(ref _errorMessage, value); }
    public bool IsSelectedForResearch { get => _isSelectedForResearch; set => SetField(ref _isSelectedForResearch, value); }

    public bool IsInternalPage => IsInternalUrl(Url);

    public static bool IsInternalUrl(string? url) =>
        string.IsNullOrWhiteSpace(url) ||
        url.StartsWith("aibrowser://", StringComparison.OrdinalIgnoreCase) ||
        url.Equals("about:blank", StringComparison.OrdinalIgnoreCase);

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? prop = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? prop = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
}
