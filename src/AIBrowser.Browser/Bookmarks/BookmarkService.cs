using System.Net;
using System.Text;
using AIBrowser.Core.Entities;
using AIBrowser.Core.Interfaces;

namespace AIBrowser.Browser.Bookmarks;

public sealed class BookmarkService
{
    private readonly IBookmarkRepository _repository;

    public BookmarkService(IBookmarkRepository repository) => _repository = repository;

    public Task<IReadOnlyList<Bookmark>> GetAllAsync(CancellationToken ct = default) => _repository.GetAllAsync(ct);
    public Task<IReadOnlyList<BookmarkFolder>> GetFoldersAsync(CancellationToken ct = default) => _repository.GetFoldersAsync(ct);
    public Task<IReadOnlyList<Bookmark>> SearchAsync(string query, CancellationToken ct = default) => _repository.SearchAsync(query, ct);
    public Task<Bookmark?> GetByUrlAsync(string url, CancellationToken ct = default) => _repository.GetByUrlAsync(url, ct);

    public async Task<bool> IsBookmarkedAsync(string url, CancellationToken ct = default) =>
        !string.IsNullOrWhiteSpace(url) && (await _repository.GetByUrlAsync(url, ct)) is not null;

    public async Task<bool> ToggleBookmarkAsync(string url, string title, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(url) || url.StartsWith("aibrowser://", StringComparison.OrdinalIgnoreCase))
            return false;

        var existing = await _repository.GetByUrlAsync(url, ct);
        if (existing is not null)
        {
            await _repository.DeleteAsync(existing.Id, ct);
            return false;
        }

        await _repository.AddAsync(new Bookmark
        {
            Url = url,
            Title = string.IsNullOrWhiteSpace(title) ? url : title
        }, ct);
        return true;
    }

    public Task<Bookmark> AddAsync(string url, string title, int? folderId = null, CancellationToken ct = default) =>
        _repository.AddAsync(new Bookmark { Url = url, Title = string.IsNullOrWhiteSpace(title) ? url : title, FolderId = folderId }, ct);

    public Task UpdateAsync(Bookmark bookmark, CancellationToken ct = default) => _repository.UpdateAsync(bookmark, ct);
    public Task DeleteAsync(int id, CancellationToken ct = default) => _repository.DeleteAsync(id, ct);
    public Task<BookmarkFolder> AddFolderAsync(string name, int? parentId = null, CancellationToken ct = default) => _repository.AddFolderAsync(name, parentId, ct);

    public async Task<string> ExportNetscapeHtmlAsync(CancellationToken ct = default)
    {
        var all = await _repository.GetAllAsync(ct);
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE NETSCAPE-Bookmark-file-1>");
        sb.AppendLine("<META HTTP-EQUIV=\"Content-Type\" CONTENT=\"text/html; charset=UTF-8\">");
        sb.AppendLine("<TITLE>AI Browser By Bipin Bookmarks</TITLE>");
        sb.AppendLine("<H1>Bookmarks</H1>");
        sb.AppendLine("<DL><p>");
        foreach (var bm in all)
        {
            string url = WebUtility.HtmlEncode(bm.Url);
            string title = WebUtility.HtmlEncode(bm.Title);
            sb.AppendLine($"    <DT><A HREF=\"{url}\">{title}</A>");
        }
        sb.AppendLine("</DL><p>");
        return sb.ToString();
    }
}
