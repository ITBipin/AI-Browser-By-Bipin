using System.Collections.ObjectModel;
using AIBrowser.Core.Models;
using AIBrowser.Shared.Constants;

namespace AIBrowser.Browser.Tabs;

/// <summary>
/// Manages browser tab lifecycle independently from WPF/WebView2 controls so it is fully unit-testable.
/// </summary>
public sealed class TabManager
{
    private readonly ObservableCollection<BrowserTabState> _tabs = new();
    private readonly Stack<string> _closedUrls = new();
    private BrowserTabState? _activeTab;
    private readonly bool _isPrivate;

    public ReadOnlyObservableCollection<BrowserTabState> Tabs { get; }
    public BrowserTabState? ActiveTab => _activeTab;
    public bool IsPrivate => _isPrivate;
    public bool CanReopenClosedTab => _closedUrls.Count > 0;

    public event EventHandler<BrowserTabState>? TabCreated;
    public event EventHandler<BrowserTabState>? TabClosed;
    public event EventHandler<BrowserTabState?>? ActiveTabChanged;

    public TabManager(bool isPrivate = false)
    {
        _isPrivate = isPrivate;
        Tabs = new ReadOnlyObservableCollection<BrowserTabState>(_tabs);
    }

    public BrowserTabState CreateTab(string? url = null, bool activate = true)
    {
        var tab = new BrowserTabState(_isPrivate, url ?? AppConstants.NewTabUrl);
        _tabs.Add(tab);
        TabCreated?.Invoke(this, tab);
        if (activate || _activeTab is null)
            ActivateTab(tab);
        return tab;
    }

    public void ActivateTab(BrowserTabState? tab)
    {
        if (tab is not null && !_tabs.Contains(tab))
            return;

        if (_activeTab is not null)
            _activeTab.IsActive = false;

        _activeTab = tab;
        if (_activeTab is not null)
            _activeTab.IsActive = true;

        ActiveTabChanged?.Invoke(this, _activeTab);
    }

    public BrowserTabState? ActivateByIdOrTitle(string idOrTitle)
    {
        if (string.IsNullOrWhiteSpace(idOrTitle))
            return null;

        var tab = _tabs.FirstOrDefault(t => t.TabId.Equals(idOrTitle, StringComparison.OrdinalIgnoreCase))
                  ?? _tabs.FirstOrDefault(t => t.Title.Contains(idOrTitle, StringComparison.OrdinalIgnoreCase))
                  ?? _tabs.FirstOrDefault(t => t.Url.Contains(idOrTitle, StringComparison.OrdinalIgnoreCase));

        if (tab is not null)
            ActivateTab(tab);

        return tab;
    }

    public bool CloseTab(BrowserTabState tab)
    {
        int index = _tabs.IndexOf(tab);
        if (index < 0)
            return false;

        if (!_isPrivate && !tab.IsInternalPage)
            _closedUrls.Push(tab.Url);

        bool wasActive = tab == _activeTab;
        _tabs.RemoveAt(index);
        TabClosed?.Invoke(this, tab);

        if (wasActive)
        {
            if (_tabs.Count > 0)
            {
                int nextIdx = Math.Clamp(index, 0, _tabs.Count - 1);
                ActivateTab(_tabs[nextIdx]);
            }
            else
            {
                ActivateTab(null);
            }
        }

        return true;
    }

    public BrowserTabState DuplicateTab(BrowserTabState tab)
    {
        return CreateTab(tab.Url, activate: true);
    }

    public BrowserTabState? ReopenLastClosedTab()
    {
        if (_closedUrls.Count == 0)
            return null;

        string url = _closedUrls.Pop();
        return CreateTab(url, activate: true);
    }

    public void SelectNextTab()
    {
        if (_tabs.Count <= 1 || _activeTab is null)
            return;

        int next = (_tabs.IndexOf(_activeTab) + 1) % _tabs.Count;
        ActivateTab(_tabs[next]);
    }

    public void SelectPreviousTab()
    {
        if (_tabs.Count <= 1 || _activeTab is null)
            return;

        int prev = (_tabs.IndexOf(_activeTab) - 1 + _tabs.Count) % _tabs.Count;
        ActivateTab(_tabs[prev]);
    }

    public IReadOnlyList<TabSnapshot> GetSnapshots() =>
        _tabs.Select(t => new TabSnapshot(t.TabId, t.Title, t.Url, t.IsActive, t.IsInternalPage)).ToList();

    public IReadOnlyList<string> GetSessionUrls() =>
        _tabs.Where(t => !t.IsInternalPage).Select(t => t.Url).ToList();
}
