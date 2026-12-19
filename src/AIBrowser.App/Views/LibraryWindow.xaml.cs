using System.IO;
using System.Windows;
using System.Windows.Controls;
using AIBrowser.Browser.Bookmarks;
using AIBrowser.Browser.Downloads;
using AIBrowser.Browser.History;
using AIBrowser.Core.Entities;
using AIBrowser.Core.Interfaces;
using AIBrowser.Shared.Extensions;
using Microsoft.Win32;

namespace AIBrowser.App.Views;

public partial class LibraryWindow : Window
{
    private readonly BookmarkService _bookmarks;
    private readonly HistoryService _history;
    private readonly DownloadManagerService _downloads;
    private readonly IResearchNoteRepository _notes;
    private readonly IAgentAuditRepository _audit;
    private readonly Action<string> _openUrl;

    public LibraryWindow(
        BookmarkService bookmarks,
        HistoryService history,
        DownloadManagerService downloads,
        IResearchNoteRepository notes,
        IAgentAuditRepository audit,
        Action<string> openUrl,
        int initialTabIndex = 0)
    {
        InitializeComponent();
        _bookmarks = bookmarks;
        _history = history;
        _downloads = downloads;
        _notes = notes;
        _audit = audit;
        _openUrl = openUrl;

        Tabs.SelectedIndex = Math.Clamp(initialTabIndex, 0, Tabs.Items.Count - 1);
        Loaded += async (_, _) => await RefreshAllAsync();
    }

    private async Task RefreshAllAsync(string query = "")
    {
        BookmarksGrid.ItemsSource = string.IsNullOrWhiteSpace(query)
            ? await _bookmarks.GetAllAsync()
            : await _bookmarks.SearchAsync(query);

        HistoryGrid.ItemsSource = string.IsNullOrWhiteSpace(query)
            ? await _history.GetRecentAsync(300)
            : await _history.SearchAsync(query);

        DownloadsGrid.ItemsSource = _downloads.Items;

        var notes = await _notes.GetAllAsync();
        if (!string.IsNullOrWhiteSpace(query))
            notes = notes.Where(n => n.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                                     n.ContentMarkdown.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        NotesList.ItemsSource = notes;

        AuditGrid.ItemsSource = await _audit.GetRecentAsync(150);
    }

    private async void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        await RefreshAllAsync(SearchBox.Text);
    }

    private void OnOpenBookmark(object sender, RoutedEventArgs e)
    {
        if (BookmarksGrid.SelectedItem is Bookmark bm)
            _openUrl(bm.Url);
    }

    private async void OnDeleteBookmark(object sender, RoutedEventArgs e)
    {
        if (BookmarksGrid.SelectedItem is Bookmark bm)
        {
            await _bookmarks.DeleteAsync(bm.Id);
            await RefreshAllAsync(SearchBox.Text);
        }
    }

    private async void OnExportBookmarks(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Filter = "HTML Bookmarks (*.html)|*.html",
            FileName = "ai-browser-bookmarks.html"
        };
        if (dlg.ShowDialog() == true)
        {
            string html = await _bookmarks.ExportNetscapeHtmlAsync();
            await File.WriteAllTextAsync(dlg.FileName, html);
            MessageBox.Show("Bookmarks exported successfully.", "AI Browser By Bipin", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void OnOpenHistory(object sender, RoutedEventArgs e)
    {
        if (HistoryGrid.SelectedItem is BrowsingHistory h)
            _openUrl(h.Url);
    }

    private async void OnDeleteHistory(object sender, RoutedEventArgs e)
    {
        if (HistoryGrid.SelectedItem is BrowsingHistory h)
        {
            await _history.DeleteAsync(h.Id);
            await RefreshAllAsync(SearchBox.Text);
        }
    }

    private async void OnClearHourHistory(object sender, RoutedEventArgs e)
    {
        await _history.ClearRangeAsync(DateTime.UtcNow.AddHours(-1));
        await RefreshAllAsync(SearchBox.Text);
    }

    private async void OnClearAllHistory(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show("Clear all browsing history?", "Confirm", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
        {
            await _history.ClearRangeAsync(null);
            await RefreshAllAsync(SearchBox.Text);
        }
    }

    private void OnOpenDownloadFolder(object sender, RoutedEventArgs e)
    {
        if (DownloadsGrid.SelectedItem is ActiveDownloadItem item)
            _downloads.OpenContainingFolder(item);
    }

    private void OnCancelDownload(object sender, RoutedEventArgs e)
    {
        if (DownloadsGrid.SelectedItem is ActiveDownloadItem item)
            _downloads.Cancel(item);
    }

    private async void OnRemoveDownload(object sender, RoutedEventArgs e)
    {
        if (DownloadsGrid.SelectedItem is ActiveDownloadItem item)
        {
            await _downloads.RemoveRecordAsync(item);
            DownloadsGrid.Items.Refresh();
        }
    }

    private void OnNoteSelected(object sender, SelectionChangedEventArgs e)
    {
        NoteContentBox.Text = NotesList.SelectedItem is SavedResearchNote n ? n.ContentMarkdown : string.Empty;
    }

    private async void OnExportNote(object sender, RoutedEventArgs e)
    {
        if (NotesList.SelectedItem is not SavedResearchNote note)
            return;

        var dlg = new SaveFileDialog
        {
            Filter = "Markdown (*.md)|*.md|Text (*.txt)|*.txt",
            FileName = $"{note.Title.SafeFileName()}.md"
        };
        if (dlg.ShowDialog() == true)
        {
            await File.WriteAllTextAsync(dlg.FileName, note.ContentMarkdown);
            MessageBox.Show("Research note exported.", "AI Browser By Bipin", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private async void OnDeleteNote(object sender, RoutedEventArgs e)
    {
        if (NotesList.SelectedItem is SavedResearchNote note)
        {
            await _notes.DeleteAsync(note.Id);
            NoteContentBox.Clear();
            await RefreshAllAsync(SearchBox.Text);
        }
    }
}
