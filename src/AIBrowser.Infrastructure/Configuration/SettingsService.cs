using System.Collections.Concurrent;
using System.Globalization;
using AIBrowser.Core.Entities;
using AIBrowser.Core.Interfaces;
using AIBrowser.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AIBrowser.Infrastructure.Configuration;

public sealed class SettingsService : ISettingsService
{
    private readonly IDbContextFactory<AIBrowserDbContext> _factory;
    private readonly ConcurrentDictionary<string, string> _cache = new(StringComparer.OrdinalIgnoreCase);

    public event EventHandler<string>? SettingChanged;

    public SettingsService(IDbContextFactory<AIBrowserDbContext> factory) => _factory = factory;

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        var entries = await db.Settings.AsNoTracking().ToListAsync(ct);
        _cache.Clear();
        foreach (var entry in entries)
        {
            _cache[entry.Key] = entry.Value;
        }
    }

    public string Get(string key, string defaultValue = "") =>
        _cache.TryGetValue(key, out var val) ? val : defaultValue;

    public bool GetBool(string key, bool defaultValue = false) =>
        _cache.TryGetValue(key, out var val) && bool.TryParse(val, out var parsed) ? parsed : defaultValue;

    public int GetInt(string key, int defaultValue = 0) =>
        _cache.TryGetValue(key, out var val) && int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : defaultValue;

    public double GetDouble(string key, double defaultValue = 0) =>
        _cache.TryGetValue(key, out var val) && double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) ? parsed : defaultValue;

    public T GetEnum<T>(string key, T defaultValue) where T : struct, Enum =>
        _cache.TryGetValue(key, out var val) && Enum.TryParse<T>(val, true, out var parsed) ? parsed : defaultValue;

    public async Task SetAsync(string key, string value, CancellationToken ct = default)
    {
        _cache[key] = value;
        await using var db = await _factory.CreateDbContextAsync(ct);
        var existing = await db.Settings.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (existing is not null)
        {
            existing.Value = value;
            existing.UpdatedAtUtc = DateTime.UtcNow;
        }
        else
        {
            db.Settings.Add(new BrowserSetting
            {
                Key = key,
                Value = value,
                UpdatedAtUtc = DateTime.UtcNow
            });
        }
        await db.SaveChangesAsync(ct);
        SettingChanged?.Invoke(this, key);
    }

    public async Task SetManyAsync(IDictionary<string, string> values, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        var keys = values.Keys.ToList();
        var existingList = await db.Settings.Where(s => keys.Contains(s.Key)).ToListAsync(ct);
        var map = existingList.ToDictionary(s => s.Key, StringComparer.OrdinalIgnoreCase);

        foreach (var (key, value) in values)
        {
            _cache[key] = value;
            if (map.TryGetValue(key, out var existing))
            {
                existing.Value = value;
                existing.UpdatedAtUtc = DateTime.UtcNow;
            }
            else
            {
                db.Settings.Add(new BrowserSetting { Key = key, Value = value, UpdatedAtUtc = DateTime.UtcNow });
            }
        }
        await db.SaveChangesAsync(ct);
        foreach (var key in keys)
            SettingChanged?.Invoke(this, key);
    }
}
