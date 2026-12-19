using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using AIBrowser.App.Views;
using AIBrowser.Browser.Bookmarks;
using AIBrowser.Browser.Downloads;
using AIBrowser.Browser.History;
using AIBrowser.Browser.Navigation;
using AIBrowser.Browser.Permissions;
using AIBrowser.Browser.Profiles;
using AIBrowser.Browser.Tabs;
using AIBrowser.Browser.WebView;
using AIBrowser.Core.Entities;
using AIBrowser.Core.Enums;
using AIBrowser.Core.Interfaces;
using AIBrowser.Core.Models;
using AIBrowser.Core.Security;
using AIBrowser.Shared.Constants;
using AIBrowser.Shared.DTOs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace AIBrowser.App;

public partial class MainWindow : Window, IBrowserActionHost
{
    private readonly IServiceProvider _services;
    private readonly ISettingsService _settings;
    private readonly ICredentialVault _vault;
    private readonly BrowserProfileManager _profileManager;
    private readonly BrowserPermissionManager _permissionManager;
    private readonly NavigationService _navigationService;
    private readonly BookmarkService _bookmarks;
    private readonly HistoryService _history;
    private readonly DownloadManagerService _downloads;
    private readonly IAIOrchestrator _ai;
    private readonly IPageContextExtractor _contextExtractor;
    private readonly IPageSummarizer _summarizer;
    private readonly IAIResearchService _research;
    private readonly IAIActionPlanner _planner;
    private readonly IAIActionExecutor _executor;
    private readonly IAIConversationService _conversations;
    private readonly IResearchNoteRepository _notes;
    private readonly IDatabaseMaintenanceService _dbMaint;
    private readonly ILogger<MainWindow> _logger;

    private readonly TabManager _tabManager;
    private readonly Dictionary<string, WebView2> _webViews = new();
    private readonly List<AIChatMessage> _sessionHistory = new();
    private readonly bool _isPrivate;
    private BrowserProfileContext _profileContext;
    private CoreWebView2Environment? _webViewEnv;
    private readonly DispatcherTimer _clockTimer;
    private CancellationTokenSource? _aiCts;
    private int? _activeConversationId;
    private string _lastAssistantResponse = string.Empty;
    private bool _isFullScreen;
    private bool _aiSidebarVisible = true;
    private bool _webViewRuntimeAvailable;

    public MainWindow(IServiceProvider services, bool isPrivate = false, string? initialUrl = null)
    {
        InitializeComponent();

        _services = services;
        _isPrivate = isPrivate;
        _settings = services.GetRequiredService<ISettingsService>();
        _vault = services.GetRequiredService<ICredentialVault>();
        _profileManager = services.GetRequiredService<BrowserProfileManager>();
        _permissionManager = services.GetRequiredService<BrowserPermissionManager>();
        _navigationService = services.GetRequiredService<NavigationService>();
        _bookmarks = services.GetRequiredService<BookmarkService>();
        _history = services.GetRequiredService<HistoryService>();
        _downloads = services.GetRequiredService<DownloadManagerService>();
        _ai = services.GetRequiredService<IAIOrchestrator>();
        _contextExtractor = services.GetRequiredService<IPageContextExtractor>();
        _summarizer = services.GetRequiredService<IPageSummarizer>();
        _research = services.GetRequiredService<IAIResearchService>();
        _planner = services.GetRequiredService<IAIActionPlanner>();
        _executor = services.GetRequiredService<IAIActionExecutor>();
        _conversations = services.GetRequiredService<IAIConversationService>();
        _notes = services.GetRequiredService<IResearchNoteRepository>();
        _dbMaint = services.GetRequiredService<IDatabaseMaintenanceService>();
        _logger = services.GetRequiredService<ILogger<MainWindow>>();

        _profileContext = isPrivate ? _profileManager.CreatePrivateProfile() : _profileManager.GetDefaultProfile();
        _tabManager = new TabManager(isPrivate);
        TabStrip.ItemsSource = _tabManager.Tabs;

        _tabManager.TabCreated += OnTabCreated;
        _tabManager.TabClosed += OnTabClosed;
        _tabManager.ActiveTabChanged += OnActiveTabChanged;

        if (_isPrivate)
        {
            Title = $"{AppConstants.FullTitle} (Private)";
            PrivateBanner.Visibility = Visibility.Visible;
            ProfileStatusText.Text = "Profile: Private (ephemeral)";
        }
        else
        {
            Title = AppConstants.FullTitle;
            ProfileStatusText.Text = "Profile: Default";
        }

        _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        _clockTimer.Tick += (_, _) => UpdateClock();
        _clockTimer.Start();
        UpdateClock();

        StateChanged += (_, _) =>
        {
            MaxBtn.Content = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
        };

        Loaded += async (_, _) => await InitializeAsync(initialUrl);
        Closing += OnWindowClosing;
    }

    private async Task InitializeAsync(string? initialUrl)
    {
        var wvStatus = WebView2RuntimeChecker.Check();
        _webViewRuntimeAvailable = wvStatus.IsInstalled;
        if (!wvStatus.IsInstalled)
        {
            RuntimeMissingOverlay.Visibility = Visibility.Visible;
            RuntimeMissingText.Text = wvStatus.Message;
            StatusText.Text = "WebView2 Runtime missing";
        }
        else
        {
            try
            {
                _webViewEnv = await _profileContext.EnsureEnvironmentAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to initialize WebView2 environment");
                RuntimeMissingOverlay.Visibility = Visibility.Visible;
                RuntimeMissingText.Text = $"WebView2 initialization failed: {ex.Message}";
                _webViewRuntimeAvailable = false;
            }
        }

        BookmarksBar.Visibility = _settings.GetBool(SettingKeys.ShowBookmarksBar, true)
            ? Visibility.Visible : Visibility.Collapsed;

        PopulateNewTabShortcuts();
        await RefreshBookmarksUiAsync();
        await RefreshFrequentSitesAsync();

        // Create initial tab
        string startUrl = !string.IsNullOrWhiteSpace(initialUrl) ? initialUrl : _navigationService.GetHomePage();
        _tabManager.CreateTab(startUrl, activate: true);

        // Non-blocking AI availability probe
        _ = RefreshAIStatusAsync();
    }

    private void UpdateClock()
    {
        bool show = _settings.GetBool(SettingKeys.ShowClockOnNewTab, true);
        ClockText.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        DateGreetingText.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (!show) return;

        var now = DateTime.Now;
        ClockText.Text = now.ToString("HH:mm");
        string greeting = now.Hour switch
        {
            < 12 => "Good morning",
            < 17 => "Good afternoon",
            _ => "Good evening"
        };
        DateGreetingText.Text = $"{greeting}  •  {now:dddd, dd MMMM yyyy}";
    }

    private void PopulateNewTabShortcuts()
    {
        QuickShortcutsPanel.Children.Clear();
        QuickShortcutDto[] defaults =
        [
            new("Microsoft Learn", "https://learn.microsoft.com", "ML", "#38BDF8"),
            new("GitHub", "https://github.com", "GH", "#8B5CF6"),
            new("YouTube", "https://www.youtube.com", "YT", "#EF4444"),
            new("DuckDuckGo", "https://duckduckgo.com", "DD", "#F59E0B"),
            new("Stack Overflow", "https://stackoverflow.com", "SO", "#FB923C"),
            new("Ollama", "https://ollama.com", "OL", "#22C55E")
        ];

        foreach (var sc in defaults)
        {
            var btn = new Button
            {
                Width = 112,
                Height = 82,
                Margin = new Thickness(0, 0, 12, 12),
                Tag = sc.Url,
                Style = (Style)FindResource("SecondaryButtonStyle"),
                Content = new StackPanel
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Children =
                    {
                        new Border
                        {
                            Width = 34, Height = 34, CornerRadius = new CornerRadius(10),
                            Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(sc.AccentHex)),
                            HorizontalAlignment = HorizontalAlignment.Center,
                            Margin = new Thickness(0, 0, 0, 6),
                            Child = new TextBlock
                            {
                                Text = sc.Symbol, Foreground = Brushes.White, FontWeight = FontWeights.Bold,
                                FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                            }
                        },
                        new TextBlock
                        {
                            Text = sc.Title, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis,
                            HorizontalAlignment = HorizontalAlignment.Center
                        }
                    }
                }
            };
            btn.Click += OnQuickLinkClick;
            QuickShortcutsPanel.Children.Add(btn);
        }
    }

    private async Task RefreshBookmarksUiAsync()
    {
        try
        {
            var list = await _bookmarks.GetAllAsync();
            BookmarksBarList.ItemsSource = list.Take(12).ToList();
            if (_tabManager.ActiveTab is not null)
                await UpdateBookmarkIconAsync(_tabManager.ActiveTab);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not load bookmarks bar");
        }
    }

    private async Task RefreshFrequentSitesAsync()
    {
        if (_isPrivate)
        {
            FrequentHeader.Visibility = Visibility.Collapsed;
            FrequentSitesPanel.Children.Clear();
            return;
        }

        try
        {
            var freq = await _history.GetFrequentAsync(6);
            FrequentSitesPanel.Children.Clear();
            FrequentHeader.Visibility = freq.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            foreach (var item in freq)
            {
                var btn = new Button
                {
                    Content = string.IsNullOrWhiteSpace(item.Title) ? item.Url : item.Title,
                    Tag = item.Url,
                    Style = (Style)FindResource("ChipButtonStyle"),
                    MaxWidth = 180,
                    ToolTip = item.Url
                };
                btn.Click += OnQuickLinkClick;
                FrequentSitesPanel.Children.Add(btn);
            }
        }
        catch { /* ignore */ }
    }

    #region Tab & WebView2 Lifecycle

    private void OnTabCreated(object? sender, BrowserTabState tab)
    {
        if (!_webViewRuntimeAvailable)
            return;

        var wv = new WebView2
        {
            Visibility = Visibility.Collapsed,
            DefaultBackgroundColor = System.Drawing.Color.FromArgb(255, 11, 16, 32)
        };
        _webViews[tab.TabId] = wv;
        WebViewHost.Children.Add(wv);

        _ = InitializeTabWebViewAsync(tab, wv);
    }

    private async Task InitializeTabWebViewAsync(BrowserTabState tab, WebView2 wv)
    {
        if (_webViewEnv is null)
            return;

        try
        {
            await wv.EnsureCoreWebView2Async(_webViewEnv);
            var core = wv.CoreWebView2;

            // Security hardening on WebView2
            core.Settings.IsGeneralAutofillEnabled = false;
            core.Settings.IsPasswordAutosaveEnabled = false;
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.IsWebMessageEnabled = false;
            core.Settings.IsStatusBarEnabled = false;

            double defaultZoom = _settings.GetDouble(SettingKeys.DefaultZoom, 1.0);
            wv.ZoomFactor = Math.Clamp(defaultZoom, 0.25, 3.0);
            tab.ZoomFactor = wv.ZoomFactor;

            core.NavigationStarting += (_, args) =>
            {
                if (!UrlValidator.IsSafeNavigationUri(args.Uri, out var reason))
                {
                    args.Cancel = true;
                    StatusText.Text = reason ?? "Navigation blocked by security policy.";
                    _logger.LogWarning("Blocked navigation to {Uri}: {Reason}", args.Uri, reason);
                    return;
                }

                tab.IsLoading = true;
                tab.ErrorMessage = null;
                if (tab.IsActive)
                {
                    LoadingBar.Visibility = Visibility.Visible;
                    ReloadBtn.Content = "\uE711";
                    StatusText.Text = $"Loading {args.Uri}...";
                    ErrorOverlay.Visibility = Visibility.Collapsed;
                }
            };

            core.SourceChanged += async (_, _) =>
            {
                tab.Url = core.Source;
                tab.SecurityState = _navigationService.GetSecurityState(core.Source);
                tab.CanGoBack = core.CanGoBack;
                tab.CanGoForward = core.CanGoForward;
                if (tab.IsActive)
                {
                    SyncToolbarWithActiveTab(tab);
                    await UpdateBookmarkIconAsync(tab);
                }
            };

            core.DocumentTitleChanged += (_, _) =>
            {
                tab.Title = string.IsNullOrWhiteSpace(core.DocumentTitle) ? tab.Url : core.DocumentTitle;
                if (tab.IsActive)
                    ContextSourceText.Text = $"Active page: {tab.Title}";
            };

            core.NavigationCompleted += async (_, args) =>
            {
                tab.IsLoading = false;
                tab.CanGoBack = core.CanGoBack;
                tab.CanGoForward = core.CanGoForward;
                tab.SecurityState = _navigationService.GetSecurityState(core.Source);

                if (!args.IsSuccess && args.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
                {
                    tab.ErrorMessage = $"Navigation error: {args.WebErrorStatus}";
                    if (tab.IsActive)
                    {
                        ErrorDetailText.Text = $"{tab.ErrorMessage}\nURL: {tab.Url}";
                        ErrorOverlay.Visibility = Visibility.Visible;
                    }
                }
                else
                {
                    tab.ErrorMessage = null;
                    await _history.RecordVisitIfAllowedAsync(core.Source, core.DocumentTitle, _isPrivate);
                }

                if (tab.IsActive)
                {
                    LoadingBar.Visibility = Visibility.Collapsed;
                    ReloadBtn.Content = "\uE72C";
                    StatusText.Text = args.IsSuccess ? "Done" : "Failed to load page";
                    SyncToolbarWithActiveTab(tab);
                }
            };

            core.NewWindowRequested += (_, args) =>
            {
                args.Handled = true;
                if (UrlValidator.IsSafeNavigationUri(args.Uri, out string? _))
                {
                    Dispatcher.Invoke(() => _tabManager.CreateTab(args.Uri, activate: true));
                }
                else
                {
                    _logger.LogWarning("Blocked unsafe popup window: {Uri}", args.Uri);
                }
            };

            core.PermissionRequested += (_, args) =>
            {
                var kind = _permissionManager.MapKind(args.PermissionKind);
                var decision = _permissionManager.Evaluate(kind);
                args.State = _permissionManager.ToWebView2State(decision);
                _logger.LogInformation("Permission {Kind} -> {Decision} for {Origin}", kind, decision, args.Uri);
            };

            core.DownloadStarting += async (_, args) =>
            {
                await _downloads.RegisterDownloadAsync(args, _isPrivate);
                Dispatcher.Invoke(() => StatusText.Text = $"Downloading {System.IO.Path.GetFileName(args.ResultFilePath)}...");
            };

            if (!tab.IsInternalPage)
            {
                wv.Source = new Uri(tab.Url);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Tab WebView2 initialization failed");
            tab.ErrorMessage = ex.Message;
            if (tab.IsActive)
            {
                ErrorDetailText.Text = ex.Message;
                ErrorOverlay.Visibility = Visibility.Visible;
            }
        }
    }

    private void OnTabClosed(object? sender, BrowserTabState tab)
    {
        if (_webViews.TryGetValue(tab.TabId, out var wv))
        {
            _webViews.Remove(tab.TabId);
            WebViewHost.Children.Remove(wv);
            try { wv.Dispose(); } catch { /* ignore */ }
        }

        if (_tabManager.Tabs.Count == 0)
        {
            _tabManager.CreateTab(AppConstants.NewTabUrl, activate: true);
        }
    }

    private void OnActiveTabChanged(object? sender, BrowserTabState? tab)
    {
        foreach (var (id, wv) in _webViews)
        {
            wv.Visibility = (tab is not null && id == tab.TabId && !tab.IsInternalPage)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        if (tab is null)
            return;

        NewTabOverlay.Visibility = tab.IsInternalPage ? Visibility.Visible : Visibility.Collapsed;
        ErrorOverlay.Visibility = (!tab.IsInternalPage && !string.IsNullOrEmpty(tab.ErrorMessage)) ? Visibility.Visible : Visibility.Collapsed;
        if (ErrorOverlay.Visibility == Visibility.Visible)
            ErrorDetailText.Text = tab.ErrorMessage;

        SyncToolbarWithActiveTab(tab);
        _ = UpdateBookmarkIconAsync(tab);
        if (tab.IsInternalPage)
            _ = RefreshFrequentSitesAsync();
    }

    private void SyncToolbarWithActiveTab(BrowserTabState tab)
    {
        AddressBar.Text = tab.IsInternalPage ? string.Empty : tab.Url;
        BackBtn.IsEnabled = tab.CanGoBack;
        ForwardBtn.IsEnabled = tab.CanGoForward;
        LoadingBar.Visibility = tab.IsLoading ? Visibility.Visible : Visibility.Collapsed;
        ReloadBtn.Content = tab.IsLoading ? "\uE711" : "\uE72C";
        ZoomStatusText.Text = $"{tab.ZoomFactor * 100:F0}%";

        SecurityIcon.Text = tab.SecurityState switch
        {
            SecurityState.Secure => "\uE72E",
            SecurityState.Insecure => "\uE7BA",
            _ => "\uE946"
        };
        SecurityIcon.Foreground = (Brush)FindResource(tab.SecurityState switch
        {
            SecurityState.Secure => "SuccessBrush",
            SecurityState.Insecure => "WarningBrush",
            _ => "AccentPrimaryBrush"
        });
        SecurityStatusText.Text = tab.SecurityState switch
        {
            SecurityState.Secure => "HTTPS Secure",
            SecurityState.Insecure => "HTTP (Not Secure)",
            _ => "Internal"
        };

        ContextSourceText.Text = tab.IsInternalPage
            ? "Active page: New Tab (no webpage text)"
            : $"Active page: {tab.Title}";
    }

    private async Task UpdateBookmarkIconAsync(BrowserTabState tab)
    {
        if (tab.IsInternalPage)
        {
            BookmarkBtn.Content = "\uE734";
            return;
        }
        bool isBm = await _bookmarks.IsBookmarkedAsync(tab.Url);
        tab.IsBookmarked = isBm;
        BookmarkBtn.Content = isBm ? "\uE735" : "\uE734";
    }

    private void NavigateTab(BrowserTabState tab, string rawInput)
    {
        var result = _navigationService.ResolveInput(rawInput);
        if (!result.IsValid)
        {
            StatusText.Text = result.RejectionReason ?? "Invalid URL.";
            MessageBox.Show(result.RejectionReason, AppConstants.FullTitle, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        tab.Url = result.TargetUrl;
        tab.ErrorMessage = null;
        tab.SecurityState = result.SecurityState;

        if (tab.IsInternalPage)
        {
            tab.Title = "New Tab";
            NewTabOverlay.Visibility = Visibility.Visible;
            ErrorOverlay.Visibility = Visibility.Collapsed;
            if (_webViews.TryGetValue(tab.TabId, out var wvInternal))
                wvInternal.Visibility = Visibility.Collapsed;
            SyncToolbarWithActiveTab(tab);
            return;
        }

        NewTabOverlay.Visibility = Visibility.Collapsed;
        ErrorOverlay.Visibility = Visibility.Collapsed;
        if (_webViews.TryGetValue(tab.TabId, out var wv))
        {
            wv.Visibility = Visibility.Visible;
            if (wv.CoreWebView2 is not null)
                wv.CoreWebView2.Navigate(result.TargetUrl);
            else
                wv.Source = new Uri(result.TargetUrl);
        }
        SyncToolbarWithActiveTab(tab);
    }

    #endregion

    #region IBrowserActionHost (Controlled Agent Mode bridge)

    public IReadOnlyList<TabSnapshot> GetOpenTabs() => _tabManager.GetSnapshots();

    public Task<string> OpenNewTabAsync(string? url, CancellationToken ct = default) =>
        Dispatcher.InvokeAsync(() => _tabManager.CreateTab(url ?? AppConstants.NewTabUrl, activate: true).TabId).Task;

    public Task NavigateActiveTabAsync(string url, CancellationToken ct = default) =>
        Dispatcher.InvokeAsync(() =>
        {
            if (_tabManager.ActiveTab is not null)
                NavigateTab(_tabManager.ActiveTab, url);
        }).Task;

    public Task SearchAsync(string query, bool newTab, CancellationToken ct = default) =>
        Dispatcher.InvokeAsync(() =>
        {
            string url = _navigationService.GetActiveSearchEngine().BuildSearchUrl(query);
            if (newTab)
                _tabManager.CreateTab(url, activate: true);
            else if (_tabManager.ActiveTab is not null)
                NavigateTab(_tabManager.ActiveTab, url);
        }).Task;

    public Task<bool> SwitchTabAsync(string tabIdOrTitle, CancellationToken ct = default) =>
        Dispatcher.InvokeAsync(() => _tabManager.ActivateByIdOrTitle(tabIdOrTitle) is not null).Task;

    public Task<bool> CloseTabAsync(string tabIdOrTitle, CancellationToken ct = default) =>
        Dispatcher.InvokeAsync(() =>
        {
            var tab = _tabManager.Tabs.FirstOrDefault(t => t.TabId.Equals(tabIdOrTitle, StringComparison.OrdinalIgnoreCase))
                      ?? _tabManager.Tabs.FirstOrDefault(t => t.Title.Contains(tabIdOrTitle, StringComparison.OrdinalIgnoreCase));
            return tab is not null && _tabManager.CloseTab(tab);
        }).Task;

    public async Task<PageContext?> ExtractPageContextAsync(string? tabId = null, CancellationToken ct = default)
    {
        var tab = Dispatcher.Invoke(() =>
            string.IsNullOrWhiteSpace(tabId)
                ? _tabManager.ActiveTab
                : _tabManager.Tabs.FirstOrDefault(t => t.TabId == tabId));

        if (tab is null || tab.IsInternalPage)
            return null;

        if (!_webViews.TryGetValue(tab.TabId, out var wv))
            return null;

        string? rawJson = null;
        await Dispatcher.InvokeAsync(async () =>
        {
            if (wv.CoreWebView2 is not null)
            {
                rawJson = await wv.CoreWebView2.ExecuteScriptAsync(_contextExtractor.GetExtractionScript());
            }
        }).Task.Unwrap();

        int maxChars = _settings.GetInt(SettingKeys.AIMaxContextChars, AppConstants.DefaultMaxContextChars);
        return await _contextExtractor.ExtractFromScriptResultAsync(tab.Url, tab.Title, rawJson, maxChars, ct);
    }

    public async Task AddBookmarkAsync(string url, string? title, CancellationToken ct = default)
    {
        await _bookmarks.AddAsync(url, title ?? url, ct: ct);
        await Dispatcher.InvokeAsync(async () => await RefreshBookmarksUiAsync()).Task.Unwrap();
    }

    public async Task ScrollActivePageAsync(string direction, CancellationToken ct = default)
    {
        string js = direction.ToLowerInvariant() switch
        {
            "up" => "window.scrollBy({top: -550, behavior: 'smooth'});",
            "down" => "window.scrollBy({top: 550, behavior: 'smooth'});",
            "top" => "window.scrollTo({top: 0, behavior: 'smooth'});",
            "bottom" => "window.scrollTo({top: document.body.scrollHeight, behavior: 'smooth'});",
            _ => ""
        };
        if (string.IsNullOrEmpty(js)) return;

        await Dispatcher.InvokeAsync(async () =>
        {
            if (_tabManager.ActiveTab is not null && _webViews.TryGetValue(_tabManager.ActiveTab.TabId, out var wv) && wv.CoreWebView2 is not null)
                await wv.CoreWebView2.ExecuteScriptAsync(js);
        }).Task.Unwrap();
    }

    public async Task<int> HighlightTextOnActivePageAsync(string text, CancellationToken ct = default)
    {
        string escaped = System.Text.Json.JsonSerializer.Serialize(text);
        string js = $"window.find({escaped}) ? 1 : 0";
        int found = 0;
        await Dispatcher.InvokeAsync(async () =>
        {
            if (_tabManager.ActiveTab is not null && _webViews.TryGetValue(_tabManager.ActiveTab.TabId, out var wv) && wv.CoreWebView2 is not null)
            {
                string res = await wv.CoreWebView2.ExecuteScriptAsync(js);
                int.TryParse(res, out found);
            }
        }).Task.Unwrap();
        return found;
    }

    #endregion

    #region Bipin AI Assistant (Ask Mode & Agent Mode)

    private async Task RefreshAIStatusAsync()
    {
        try
        {
            var status = await _ai.CheckActiveProviderAsync();
            AIStatusBadge.Text = status.IsAvailable ? _ai.GetActiveProvider().DisplayName : "Offline";
            AIStatusFooterText.Text = status.IsAvailable ? $"AI: {_ai.ActiveProviderType} Ready" : "AI: Offline";
            AIStatusDot.Background = (Brush)FindResource(status.IsAvailable ? "SuccessBrush" : "WarningBrush");

            ModelCombo.ItemsSource = status.Models;
            if (status.Models.Count > 0)
            {
                var match = status.Models.FirstOrDefault(m => m.Id.Equals(_ai.ActiveModel, StringComparison.OrdinalIgnoreCase))
                            ?? status.Models[0];
                ModelCombo.SelectedItem = match;
                _ai.ActiveModel = match.Id;
            }
        }
        catch (Exception ex)
        {
            AIStatusBadge.Text = "Offline";
            AIStatusFooterText.Text = "AI: Offline";
            _logger.LogWarning(ex, "AI status check failed");
        }
    }

    private async Task<bool> EnsureCloudConsentAsync()
    {
        var provider = _ai.GetActiveProvider();
        if (provider.IsLocal || provider.ProviderType == AIProviderType.None)
            return true;

        if (_settings.GetBool(SettingKeys.AICloudConsentGranted, false))
            return true;

        var dialog = new CloudConsentDialog(provider.DisplayName) { Owner = this };
        bool? ok = dialog.ShowDialog();
        if (ok == true && dialog.RememberConsent)
            await _settings.SetAsync(SettingKeys.AICloudConsentGranted, "true");
        return ok == true;
    }

    private TextBlock AddChatBubble(string senderLabel, string initialText, bool isUser, bool isWarning = false)
    {
        var tb = new TextBlock
        {
            Text = initialText,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12.2,
            Foreground = (Brush)FindResource(isUser ? "TextPrimaryBrush" : isWarning ? "WarningBrush" : "TextPrimaryBrush")
        };

        var border = new Border
        {
            Background = (Brush)FindResource(isUser ? "BgHoverBrush" : "BgElevatedBrush"),
            BorderBrush = (Brush)FindResource(isUser ? "AccentPrimaryBrush" : isWarning ? "WarningBrush" : "BorderSubtleBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(isUser ? 32 : 0, 0, isUser ? 0 : 12, 8),
            Child = new StackPanel
            {
                Children =
                {
                    new TextBlock
                    {
                        Text = senderLabel, FontSize = 10, FontWeight = FontWeights.SemiBold,
                        Foreground = (Brush)FindResource(isUser ? "AccentPrimaryBrush" : isWarning ? "WarningBrush" : "TextMutedBrush"),
                        Margin = new Thickness(0, 0, 0, 3)
                    },
                    tb
                }
            }
        };

        AIMessagesPanel.Children.Add(border);
        AIChatScroll.ScrollToEnd();
        return tb;
    }

    private void SetAIGenerating(bool busy)
    {
        SendAIBtn.IsEnabled = !busy;
        StopAIBtn.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
    }

    private async Task RunAskStreamAsync(string displayPrompt, Func<CancellationToken, IAsyncEnumerable<AIStreamChunk>> streamFactory)
    {
        if (!await EnsureCloudConsentAsync())
            return;

        _aiCts?.Cancel();
        _aiCts = new CancellationTokenSource();
        var ct = _aiCts.Token;

        AddChatBubble("You", displayPrompt, isUser: true);
        var replyBlock = AddChatBubble("Bipin AI", "Thinking...", isUser: false);
        SetAIGenerating(true);

        var sb = new StringBuilder();
        try
        {
            await foreach (var chunk in streamFactory(ct))
            {
                if (!string.IsNullOrEmpty(chunk.Error))
                {
                    sb.Append(sb.Length > 0 ? $"\n\n[{chunk.Error}]" : chunk.Error);
                    replyBlock.Text = sb.ToString();
                    break;
                }
                sb.Append(chunk.Delta);
                replyBlock.Text = sb.ToString();
                AIChatScroll.ScrollToEnd();
            }

            _lastAssistantResponse = sb.ToString();
            _sessionHistory.Add(new AIChatMessage(AIMessageRole.User, displayPrompt));
            _sessionHistory.Add(new AIChatMessage(AIMessageRole.Assistant, _lastAssistantResponse));

            if (!_isPrivate && !string.IsNullOrWhiteSpace(_lastAssistantResponse))
            {
                if (_activeConversationId is null)
                {
                    var conv = await _conversations.CreateConversationAsync(
                        displayPrompt.Length > 60 ? displayPrompt[..60] : displayPrompt,
                        AssistantMode.Ask, _ai.ActiveProviderType, _ai.ActiveModel, _tabManager.ActiveTab?.Url);
                    _activeConversationId = conv.Id;
                }
                await _conversations.AddMessageAsync(_activeConversationId.Value, AIMessageRole.User, displayPrompt);
                await _conversations.AddMessageAsync(_activeConversationId.Value, AIMessageRole.Assistant, _lastAssistantResponse, modelUsed: _ai.ActiveModel);
            }
        }
        catch (OperationCanceledException)
        {
            replyBlock.Text = sb.Length > 0 ? sb + "\n[Stopped]" : "[Stopped by user]";
        }
        finally
        {
            SetAIGenerating(false);
        }
    }

    private async Task RunAgentTaskAsync(string goal)
    {
        if (!await EnsureCloudConsentAsync())
            return;

        _aiCts?.Cancel();
        _aiCts = new CancellationTokenSource();
        var ct = _aiCts.Token;

        AddChatBubble("You (Agent Goal)", goal, isUser: true);
        var planBlock = AddChatBubble("Bipin AI Agent", "Planning safe browser actions...", isUser: false);
        SetAIGenerating(true);

        try
        {
            PageContext? activeCtx = IncludeContextCheck.IsChecked == true
                ? await ExtractPageContextAsync(ct: ct)
                : null;

            if (activeCtx?.PotentialPromptInjectionDetected == true)
            {
                AddChatBubble("Security Notice",
                    "Automated scan detected possible prompt-injection patterns on this webpage. Untrusted page text is isolated and cannot authorize actions.",
                    isUser: false, isWarning: true);
            }

            var plan = await _planner.CreatePlanAsync(goal, _tabManager.GetSnapshots(), activeCtx, ct);
            var planSb = new StringBuilder();
            planSb.AppendLine($"Plan: {plan.Summary}");
            for (int i = 0; i < plan.Steps.Count; i++)
                planSb.AppendLine($"  {i + 1}. [{plan.Steps[i].ActionId}] {plan.Steps[i].Description}");
            planBlock.Text = planSb.ToString().TrimEnd();

            var logBlock = AddChatBubble("Agent Execution", "Running allowlisted steps...", isUser: false);
            var execSb = new StringBuilder();
            await _executor.ExecutePlanAsync(plan, this, result =>
            {
                Dispatcher.Invoke(() =>
                {
                    execSb.AppendLine($"• [{result.Status}] {result.ActionId}: {result.Message}");
                    if (!string.IsNullOrWhiteSpace(result.OutputData) && result.ActionId == AgentActionAllowlist.CompareTabs)
                    {
                        execSb.AppendLine();
                        execSb.AppendLine(result.OutputData);
                        _lastAssistantResponse = result.OutputData;
                    }
                    logBlock.Text = execSb.ToString().TrimEnd();
                    AIChatScroll.ScrollToEnd();
                });
            }, ct);
        }
        catch (OperationCanceledException)
        {
            AddChatBubble("Bipin AI Agent", "Agent stopped by user.", isUser: false, isWarning: true);
        }
        finally
        {
            SetAIGenerating(false);
        }
    }

    private async void OnSendAIClick(object sender, RoutedEventArgs e)
    {
        string text = AIInputBox.Text.Trim();
        if (string.IsNullOrEmpty(text))
            return;

        AIInputBox.Clear();
        if (AgentModeRadio.IsChecked == true)
        {
            await RunAgentTaskAsync(text);
        }
        else
        {
            PageContext? ctx = IncludeContextCheck.IsChecked == true ? await ExtractPageContextAsync() : null;
            if (ctx?.PotentialPromptInjectionDetected == true)
            {
                AddChatBubble("Security Notice",
                    "Prompt-injection patterns were detected on this webpage. Bipin AI will treat page text strictly as passive data.",
                    isUser: false, isWarning: true);
            }
            await RunAskStreamAsync(text, ct => _ai.AskAsync(text, _sessionHistory.ToList(), ctx, ct: ct));
        }
    }

    private void OnAIInputKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            e.Handled = true;
            OnSendAIClick(sender, e);
        }
    }

    private void OnStopAIClick(object sender, RoutedEventArgs e) => _aiCts?.Cancel();

    private void OnClearAIChatClick(object sender, RoutedEventArgs e)
    {
        _sessionHistory.Clear();
        _activeConversationId = null;
        _lastAssistantResponse = string.Empty;
        AIMessagesPanel.Children.Clear();
        AddChatBubble("Bipin AI", "Conversation cleared. Ready to help!", isUser: false);
    }

    private void OnAIModeChanged(object sender, RoutedEventArgs e)
    {
        if (AskQuickActions is null) return;
        AskQuickActions.Visibility = AskModeRadio.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnModelSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ModelCombo.SelectedItem is AIModelInfo info)
        {
            _ai.ActiveModel = info.Id;
            _ = _settings.SetAsync(SettingKeys.AIModel, info.Id);
        }
    }

    private async void OnRefreshModelsClick(object sender, RoutedEventArgs e) => await RefreshAIStatusAsync();

    private async void OnQuickSummarize(object sender, RoutedEventArgs e)
    {
        var ctx = await ExtractPageContextAsync();
        if (ctx is null) { AddChatBubble("Bipin AI", "Open a webpage first to summarize it.", false); return; }
        await RunAskStreamAsync("Summarize this webpage", ct => _summarizer.SummarizeAsync(ctx, null, ct));
    }

    private async void OnQuickHindiSummary(object sender, RoutedEventArgs e)
    {
        var ctx = await ExtractPageContextAsync();
        if (ctx is null) { AddChatBubble("Bipin AI", "Open a webpage first to summarize it in Hindi.", false); return; }
        await RunAskStreamAsync("Summarize this webpage in Hindi", ct => _summarizer.SummarizeAsync(ctx, "Hindi", ct));
    }

    private async void OnQuickNotes(object sender, RoutedEventArgs e)
    {
        var ctx = await ExtractPageContextAsync();
        if (ctx is null) { AddChatBubble("Bipin AI", "Open a webpage first to generate notes.", false); return; }
        await RunAskStreamAsync("Generate structured notes", ct => _summarizer.GenerateNotesAsync(ctx, ct));
    }

    private async void OnQuickFaqs(object sender, RoutedEventArgs e)
    {
        var ctx = await ExtractPageContextAsync();
        if (ctx is null) { AddChatBubble("Bipin AI", "Open a webpage first to extract FAQs.", false); return; }
        await RunAskStreamAsync("Extract FAQs from this webpage", ct => _summarizer.ExtractFaqsAsync(ctx, ct));
    }

    private async void OnQuickCompareTabs(object sender, RoutedEventArgs e)
    {
        if (!await EnsureCloudConsentAsync()) return;
        var openTabs = _tabManager.Tabs.Where(t => !t.IsInternalPage).Take(5).ToList();
        if (openTabs.Count < 2)
        {
            AddChatBubble("Bipin AI", "Open at least 2 webpage tabs to compare them.", false);
            return;
        }

        AddChatBubble("You", $"Compare {openTabs.Count} open tabs", true);
        var reply = AddChatBubble("Bipin AI Research", "Extracting bounded text from open tabs and comparing...", false);
        SetAIGenerating(true);
        try
        {
            var contexts = new List<PageContext>();
            foreach (var t in openTabs)
            {
                var c = await ExtractPageContextAsync(t.TabId);
                if (c is not null) contexts.Add(c);
            }
            var res = await _research.CompareTabsAsync("Compare these open tabs and highlight key differences.", contexts);
            reply.Text = string.IsNullOrWhiteSpace(res.ErrorMessage) ? res.SummaryMarkdown : res.ErrorMessage;
            _lastAssistantResponse = res.SummaryMarkdown;
        }
        finally
        {
            SetAIGenerating(false);
        }
    }

    private async void OnSaveLastNoteClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_lastAssistantResponse))
        {
            MessageBox.Show("No AI response available to save yet.", AppConstants.FullTitle, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string title = _tabManager.ActiveTab is not null && !_tabManager.ActiveTab.IsInternalPage
            ? $"Notes: {_tabManager.ActiveTab.Title}"
            : $"Bipin AI Note ({DateTime.Now:yyyy-MM-dd HH:mm})";

        await _notes.AddAsync(new SavedResearchNote
        {
            Title = title,
            ContentMarkdown = _lastAssistantResponse,
            Tags = "bipin-ai"
        });
        StatusText.Text = $"Saved research note: {title}";
    }

    #endregion

    #region Toolbar, Window & Keyboard Events

    private void OnMinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void OnMaximizeClick(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void OnCloseWindowClick(object sender, RoutedEventArgs e) => Close();

    private void OnTabMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { Tag: BrowserTabState tab })
            _tabManager.ActivateTab(tab);
    }

    private void OnTabCloseButtonClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is FrameworkElement { Tag: BrowserTabState tab })
            _tabManager.CloseTab(tab);
    }

    private void OnContextDuplicateTab(object sender, RoutedEventArgs e)
    {
        if (_tabManager.ActiveTab is not null)
            _tabManager.DuplicateTab(_tabManager.ActiveTab);
    }

    private void OnContextReloadTab(object sender, RoutedEventArgs e) => ReloadActiveTab();

    private void OnContextCloseTab(object sender, RoutedEventArgs e)
    {
        if (_tabManager.ActiveTab is not null)
            _tabManager.CloseTab(_tabManager.ActiveTab);
    }

    private void OnNewTabClick(object sender, RoutedEventArgs e) => _tabManager.CreateTab(AppConstants.NewTabUrl, true);

    private void OnBackClick(object sender, RoutedEventArgs e)
    {
        if (_tabManager.ActiveTab is not null && _webViews.TryGetValue(_tabManager.ActiveTab.TabId, out var wv) && wv.CoreWebView2?.CanGoBack == true)
            wv.CoreWebView2.GoBack();
    }

    private void OnForwardClick(object sender, RoutedEventArgs e)
    {
        if (_tabManager.ActiveTab is not null && _webViews.TryGetValue(_tabManager.ActiveTab.TabId, out var wv) && wv.CoreWebView2?.CanGoForward == true)
            wv.CoreWebView2.GoForward();
    }

    private void OnReloadOrStopClick(object sender, RoutedEventArgs e)
    {
        if (_tabManager.ActiveTab is not null && _tabManager.ActiveTab.IsLoading && _webViews.TryGetValue(_tabManager.ActiveTab.TabId, out var wv))
            wv.CoreWebView2?.Stop();
        else
            ReloadActiveTab();
    }

    private void ReloadActiveTab()
    {
        if (_tabManager.ActiveTab is not null && !_tabManager.ActiveTab.IsInternalPage &&
            _webViews.TryGetValue(_tabManager.ActiveTab.TabId, out var wv) && wv.CoreWebView2 is not null)
        {
            wv.CoreWebView2.Reload();
        }
    }

    private void OnHomeClick(object sender, RoutedEventArgs e)
    {
        if (_tabManager.ActiveTab is not null)
            NavigateTab(_tabManager.ActiveTab, _navigationService.GetHomePage());
    }

    private void OnRetryErrorClick(object sender, RoutedEventArgs e)
    {
        if (_tabManager.ActiveTab is not null)
            NavigateTab(_tabManager.ActiveTab, _tabManager.ActiveTab.Url);
    }

    private void OnAddressBarKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _tabManager.ActiveTab is not null)
        {
            e.Handled = true;
            NavigateTab(_tabManager.ActiveTab, AddressBar.Text);
        }
    }

    private void OnAddressBarGotFocus(object sender, KeyboardFocusChangedEventArgs e) => AddressBar.SelectAll();

    private void OnNewTabSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            OnNewTabSearchClick(sender, e);
    }

    private void OnNewTabSearchClick(object sender, RoutedEventArgs e)
    {
        if (_tabManager.ActiveTab is not null && !string.IsNullOrWhiteSpace(NewTabSearchBox.Text))
        {
            NavigateTab(_tabManager.ActiveTab, NewTabSearchBox.Text);
            NewTabSearchBox.Clear();
        }
    }

    private void OnNewTabAskAIClick(object sender, RoutedEventArgs e)
    {
        if (!_aiSidebarVisible)
            OnToggleAISidebarClick(sender, e);
        if (!string.IsNullOrWhiteSpace(NewTabSearchBox.Text))
        {
            AIInputBox.Text = NewTabSearchBox.Text;
            NewTabSearchBox.Clear();
            OnSendAIClick(sender, e);
        }
    }

    private void OnQuickLinkClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string url } && _tabManager.ActiveTab is not null)
            NavigateTab(_tabManager.ActiveTab, url);
    }

    private async void OnToggleBookmarkClick(object sender, RoutedEventArgs e)
    {
        var tab = _tabManager.ActiveTab;
        if (tab is null || tab.IsInternalPage) return;

        bool added = await _bookmarks.ToggleBookmarkAsync(tab.Url, tab.Title);
        StatusText.Text = added ? "Bookmark added." : "Bookmark removed.";
        await RefreshBookmarksUiAsync();
    }

    private void OpenLibrary(int tabIndex)
    {
        var win = new LibraryWindow(_bookmarks, _history, _downloads, _notes,
            _services.GetRequiredService<IAgentAuditRepository>(),
            url => _tabManager.CreateTab(url, true), tabIndex)
        {
            Owner = this
        };
        win.Show();
    }

    private void OnBookmarksClick(object sender, RoutedEventArgs e) => OpenLibrary(0);
    private void OnHistoryClick(object sender, RoutedEventArgs e) => OpenLibrary(1);
    private void OnDownloadsClick(object sender, RoutedEventArgs e) => OpenLibrary(2);

    private void OnPrivateWindowClick(object sender, RoutedEventArgs e)
    {
        var privateWin = App.OpenBrowserWindow(isPrivate: true);
        privateWin.Show();
    }

    private void OnToggleAISidebarClick(object sender, RoutedEventArgs e)
    {
        _aiSidebarVisible = !_aiSidebarVisible;
        AISidebarColumn.Width = _aiSidebarVisible ? new GridLength(390) : new GridLength(0);
        AISidebar.Visibility = _aiSidebarVisible ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        var win = new SettingsWindow(_settings, _vault, _ai, _dbMaint) { Owner = this };
        if (win.ShowDialog() == true)
        {
            BookmarksBar.Visibility = _settings.GetBool(SettingKeys.ShowBookmarksBar, true)
                ? Visibility.Visible : Visibility.Collapsed;
            UpdateClock();
            await RefreshAIStatusAsync();
        }
    }

    private void AdjustZoom(double delta)
    {
        var tab = _tabManager.ActiveTab;
        if (tab is null) return;

        tab.ZoomFactor = delta == 0 ? 1.0 : Math.Clamp(tab.ZoomFactor + delta, 0.25, 3.0);
        if (_webViews.TryGetValue(tab.TabId, out var wv))
            wv.ZoomFactor = tab.ZoomFactor;
        ZoomStatusText.Text = $"{tab.ZoomFactor * 100:F0}%";
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        bool shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

        if (ctrl && !shift && e.Key == Key.T) { _tabManager.CreateTab(AppConstants.NewTabUrl, true); e.Handled = true; }
        else if (ctrl && shift && e.Key == Key.T) { _tabManager.ReopenLastClosedTab(); e.Handled = true; }
        else if (ctrl && !shift && e.Key == Key.W && _tabManager.ActiveTab is not null) { _tabManager.CloseTab(_tabManager.ActiveTab); e.Handled = true; }
        else if (ctrl && !shift && e.Key == Key.L) { AddressBar.Focus(); AddressBar.SelectAll(); e.Handled = true; }
        else if (ctrl && !shift && e.Key == Key.R) { ReloadActiveTab(); e.Handled = true; }
        else if (ctrl && !shift && e.Key == Key.D) { OnToggleBookmarkClick(sender, e); e.Handled = true; }
        else if (ctrl && !shift && e.Key == Key.H) { OpenLibrary(1); e.Handled = true; }
        else if (ctrl && !shift && e.Key == Key.J) { OpenLibrary(2); e.Handled = true; }
        else if (ctrl && shift && e.Key == Key.N) { OnPrivateWindowClick(sender, e); e.Handled = true; }
        else if (ctrl && !shift && e.Key == Key.Tab) { _tabManager.SelectNextTab(); e.Handled = true; }
        else if (ctrl && shift && e.Key == Key.Tab) { _tabManager.SelectPreviousTab(); e.Handled = true; }
        else if (ctrl && (e.Key == Key.OemPlus || e.Key == Key.Add)) { AdjustZoom(0.1); e.Handled = true; }
        else if (ctrl && (e.Key == Key.OemMinus || e.Key == Key.Subtract)) { AdjustZoom(-0.1); e.Handled = true; }
        else if (ctrl && e.Key == Key.D0) { AdjustZoom(0); e.Handled = true; }
        else if (e.Key == Key.F11)
        {
            _isFullScreen = !_isFullScreen;
            WindowState = _isFullScreen ? WindowState.Maximized : WindowState.Normal;
            e.Handled = true;
        }
    }

    private void OnWindowClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_settings.GetBool(SettingKeys.ConfirmCloseMultipleTabs, true) && _tabManager.Tabs.Count > 1)
        {
            var res = MessageBox.Show(
                $"Close {_tabManager.Tabs.Count} open tabs?",
                AppConstants.FullTitle,
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (res != MessageBoxResult.Yes)
            {
                e.Cancel = true;
                return;
            }
        }

        _clockTimer.Stop();
        _aiCts?.Cancel();
        foreach (var wv in _webViews.Values)
        {
            try { wv.Dispose(); } catch { /* ignore */ }
        }
        _webViews.Clear();

        if (_isPrivate)
        {
            _profileManager.CleanupPrivateProfile(_profileContext);
        }
    }

    #endregion
}
