using AIBrowser.Core.Security;
using AIBrowser.Shared.Constants;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace AIBrowser.Infrastructure.Logging;

public sealed class SecretRedactingEnricher : ILogEventEnricher
{
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        var updates = new List<LogEventProperty>();
        foreach (var (name, value) in logEvent.Properties)
        {
            if (value is ScalarValue { Value: string s })
            {
                string redacted = SensitiveDataFilter.RedactSecrets(s);
                if (!string.Equals(redacted, s, StringComparison.Ordinal))
                {
                    updates.Add(propertyFactory.CreateProperty(name, redacted));
                }
            }
        }

        foreach (var prop in updates)
            logEvent.AddOrUpdateProperty(prop);
    }
}

public static class LoggingSetup
{
    public static ILogger CreateLogger()
    {
        Directory.CreateDirectory(AppConstants.LogsFolder);
        string logPath = Path.Combine(AppConstants.LogsFolder, "aibrowser-.log");

        return new LoggerConfiguration()
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .Enrich.With<SecretRedactingEnricher>()
            .WriteTo.File(
                logPath,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 7,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
    }

    public static void ClearLogs()
    {
        if (!Directory.Exists(AppConstants.LogsFolder))
            return;

        foreach (var file in Directory.GetFiles(AppConstants.LogsFolder, "*.log"))
        {
            try { File.Delete(file); } catch { /* ignore locked current log */ }
        }
    }
}
