using AIBrowser.Core.Entities;
using AIBrowser.Core.Interfaces;

namespace AIBrowser.Browser.History;

public sealed class HistoryService
{
    private readonly IHistoryRepository _repository;

    public HistoryService(IHistoryRepository repository) => _repository = repository;

    public Task<IReadOnlyList<BrowsingHistory>> GetRecentAsync(int count = 200, CancellationToken ct = default) =>
        _repository.GetRecentAsync(count, ct);

    public Task<IReadOnlyList<BrowsingHistory>> GetFrequentAsync(int count = 8, CancellationToken ct = default) =>
        _repository.GetFrequentAsync(count, ct);

    public Task<IReadOnlyList<BrowsingHistory>> SearchAsync(string query, DateTime? fromUtc = null, DateTime? toUtc = null, CancellationToken ct = default) =>
        _repository.SearchAsync(query, fromUtc, toUtc, ct);

    public Task RecordVisitIfAllowedAsync(string url, string title, bool isPrivate, string? faviconUrl = null, CancellationToken ct = default)
    {
        if (isPrivate)
            return Task.CompletedTask;

        return _repository.RecordVisitAsync(url, title, faviconUrl, ct);
    }

    public Task DeleteAsync(int id, CancellationToken ct = default) => _repository.DeleteAsync(id, ct);
    public Task ClearRangeAsync(DateTime? sinceUtc, CancellationToken ct = default) => _repository.ClearRangeAsync(sinceUtc, ct);
}
