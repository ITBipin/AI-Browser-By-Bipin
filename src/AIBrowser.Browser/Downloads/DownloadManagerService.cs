using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using AIBrowser.Core.Entities;
using AIBrowser.Core.Enums;
using AIBrowser.Core.Interfaces;
using AIBrowser.Core.Security;
using AIBrowser.Shared.Constants;
using AIBrowser.Shared.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Core;

namespace AIBrowser.Browser.Downloads;

public sealed class ActiveDownloadItem
{
    public DownloadRecord Record { get; }
    public CoreWebView2DownloadOperation? Operation { get; set; }
    public event EventHandler? Changed;

    public ActiveDownloadItem(DownloadRecord record, CoreWebView2DownloadOperation? operation = null)
    {
        Record = record;
        Operation = operation;
    }

    public void NotifyChanged() => Changed?.Invoke(this, EventArgs.Empty);
}

public sealed class DownloadManagerService
{
    private readonly IDownloadRepository _repository;
    private readonly ISettingsService _settings;
    private readonly ILogger<DownloadManagerService> _logger;
    private readonly ObservableCollection<ActiveDownloadItem> _items = new();

    public ReadOnlyObservableCollection<ActiveDownloadItem> Items { get; }
    public event EventHandler<ActiveDownloadItem>? DownloadStarted;
    public event EventHandler<ActiveDownloadItem>? DownloadWarning;

    public DownloadManagerService(
        IDownloadRepository repository,
        ISettingsService settings,
        ILogger<DownloadManagerService> logger)
    {
        _repository = repository;
        _settings = settings;
        _logger = logger;
        Items = new ReadOnlyObservableCollection<ActiveDownloadItem>(_items);
    }

    public async Task LoadHistoryAsync(CancellationToken ct = default)
    {
        var saved = await _repository.GetAllAsync(ct);
        _items.Clear();
        foreach (var rec in saved)
        {
            _items.Add(new ActiveDownloadItem(rec));
        }
    }

    public string GetDownloadDirectory()
    {
        string configured = _settings.Get(SettingKeys.DownloadDirectory, AppConstants.DefaultDownloadFolder);
        if (string.IsNullOrWhiteSpace(configured))
            configured = AppConstants.DefaultDownloadFolder;

        Directory.CreateDirectory(configured);
        return configured;
    }

    public string ResolveUniqueDestinationPath(string directory, string originalFileName)
    {
        string safeName = originalFileName.SafeFileName();
        string full = Path.Combine(directory, safeName);
        if (!File.Exists(full))
            return full;

        string nameOnly = Path.GetFileNameWithoutExtension(safeName);
        string ext = Path.GetExtension(safeName);
        int counter = 1;
        while (File.Exists(full))
        {
            full = Path.Combine(directory, $"{nameOnly} ({counter}){ext}");
            counter++;
        }
        return full;
    }

    public async Task RegisterDownloadAsync(CoreWebView2DownloadStartingEventArgs args, bool isPrivate)
    {
        string dir = GetDownloadDirectory();
        string originalName = Path.GetFileName(args.ResultFilePath);
        if (string.IsNullOrWhiteSpace(originalName))
            originalName = "download";

        string destPath = ResolveUniqueDestinationPath(dir, originalName);
        args.ResultFilePath = destPath;
        args.Handled = true; // Use AI Browser's download manager UI instead of silent popup

        bool isDangerous = UrlValidator.IsDangerousDownloadExtension(destPath);
        var record = new DownloadRecord
        {
            FileName = Path.GetFileName(destPath),
            SourceUrl = args.DownloadOperation.Uri,
            DestinationPath = destPath,
            TotalBytes = (long)(args.DownloadOperation.TotalBytesToReceive ?? 0),
            ReceivedBytes = args.DownloadOperation.BytesReceived,
            State = DownloadState.InProgress,
            MimeType = args.DownloadOperation.MimeType,
            IsDangerous = isDangerous,
            IsPrivate = isPrivate,
            StartedAtUtc = DateTime.UtcNow
        };

        if (!isPrivate)
        {
            await _repository.AddAsync(record);
        }

        var item = new ActiveDownloadItem(record, args.DownloadOperation);
        _items.Insert(0, item);
        DownloadStarted?.Invoke(this, item);

        if (isDangerous)
        {
            DownloadWarning?.Invoke(this, item);
            _logger.LogWarning("Potentially dangerous download flagged: {FileName}", record.FileName);
        }

        args.DownloadOperation.BytesReceivedChanged += (_, _) =>
        {
            item.Record.ReceivedBytes = args.DownloadOperation.BytesReceived;
            item.Record.TotalBytes = (long)(args.DownloadOperation.TotalBytesToReceive ?? (ulong)item.Record.TotalBytes);
            item.NotifyChanged();
        };

        args.DownloadOperation.StateChanged += async (_, _) =>
        {
            item.Record.State = args.DownloadOperation.State switch
            {
                CoreWebView2DownloadState.InProgress => DownloadState.InProgress,
                CoreWebView2DownloadState.Completed => DownloadState.Completed,
                CoreWebView2DownloadState.Interrupted => args.DownloadOperation.InterruptReason == CoreWebView2DownloadInterruptReason.UserCanceled
                    ? DownloadState.Cancelled
                    : DownloadState.Interrupted,
                _ => DownloadState.Failed
            };

            if (item.Record.State == DownloadState.Completed)
            {
                item.Record.CompletedAtUtc = DateTime.UtcNow;
                item.Record.ReceivedBytes = item.Record.TotalBytes > 0 ? item.Record.TotalBytes : args.DownloadOperation.BytesReceived;
            }
            else if (item.Record.State == DownloadState.Interrupted)
            {
                item.Record.ErrorMessage = args.DownloadOperation.InterruptReason.ToString();
            }

            item.NotifyChanged();
            if (!isPrivate)
            {
                try { await _repository.UpdateAsync(item.Record); } catch { /* ignore */ }
            }
        };
    }

    public void Pause(ActiveDownloadItem item)
    {
        if (item.Operation?.CanResume == false && item.Record.State == DownloadState.InProgress)
        {
            item.Operation.Pause();
            item.Record.State = DownloadState.Paused;
            item.NotifyChanged();
        }
    }

    public void Resume(ActiveDownloadItem item)
    {
        if (item.Operation?.CanResume == true)
        {
            item.Operation.Resume();
            item.Record.State = DownloadState.InProgress;
            item.NotifyChanged();
        }
    }

    public void Cancel(ActiveDownloadItem item)
    {
        try
        {
            item.Operation?.Cancel();
            item.Record.State = DownloadState.Cancelled;
            item.NotifyChanged();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to cancel download {File}", item.Record.FileName);
        }
    }

    public void OpenContainingFolder(ActiveDownloadItem item)
    {
        if (string.IsNullOrWhiteSpace(item.Record.DestinationPath))
            return;

        string dir = Path.GetDirectoryName(item.Record.DestinationPath) ?? GetDownloadDirectory();
        if (File.Exists(item.Record.DestinationPath))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{item.Record.DestinationPath}\"") { UseShellExecute = true });
        }
        else if (Directory.Exists(dir))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
        }
    }

    public async Task RemoveRecordAsync(ActiveDownloadItem item)
    {
        _items.Remove(item);
        if (!item.Record.IsPrivate && item.Record.Id > 0)
        {
            await _repository.DeleteAsync(item.Record.Id);
        }
    }
}
