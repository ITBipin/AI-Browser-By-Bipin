using System.Windows;
using System.Windows.Threading;
using AIBrowser.AI;
using AIBrowser.App.Views;
using AIBrowser.Browser.Bookmarks;
using AIBrowser.Browser.Downloads;
using AIBrowser.Browser.History;
using AIBrowser.Browser.Navigation;
using AIBrowser.Browser.Permissions;
using AIBrowser.Browser.Profiles;
using AIBrowser.Core.Enums;
using AIBrowser.Core.Interfaces;
using AIBrowser.Core.Models;
using AIBrowser.Infrastructure;
using AIBrowser.Infrastructure.Logging;
using AIBrowser.Shared.Constants;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;

namespace AIBrowser.App;

public partial class App : Application
{
    public static ServiceProvider Services { get; private set; } = null!;

    private sealed class DialogActionApprovalService : IAIActionApprovalService
    {
        public Task<bool> RequestApprovalAsync(
            AgentActionRequest request,
            AgentActionDefinition definition,
            string reason,
            CancellationToken ct = default)
        {
            return Current.Dispatcher.InvokeAsync(() =>
            {
                var owner = Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive) ?? Current.MainWindow;
                var dialog = new ApprovalDialog(definition, request, reason) { Owner = owner };
                return dialog.ShowDialog() == true;
            }).Task;
        }
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        Log.Logger = LoggingSetup.CreateLogger();
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;

        try
        {
            var sc = new ServiceCollection();
            sc.AddLogging(b => b.ClearProviders().AddSerilog(Log.Logger, dispose: false));
            sc.AddAIBrowserInfrastructure();
            sc.AddAIBrowserAI();
            sc.AddSingleton<IAIActionApprovalService, DialogActionApprovalService>();
            sc.AddSingleton<BrowserProfileManager>();
            sc.AddSingleton<BrowserPermissionManager>();
            sc.AddSingleton<NavigationService>();
            sc.AddSingleton<BookmarkService>();
            sc.AddSingleton<HistoryService>();
            sc.AddSingleton<DownloadManagerService>();

            Services = sc.BuildServiceProvider();

            var dbMaint = Services.GetRequiredService<IDatabaseMaintenanceService>();
            await dbMaint.InitializeDatabaseAsync();

            var settings = Services.GetRequiredService<ISettingsService>();
            await settings.InitializeAsync();

            var downloads = Services.GetRequiredService<DownloadManagerService>();
            await downloads.LoadHistoryAsync();

            Services.GetRequiredService<BrowserProfileManager>().CleanupStalePrivateProfiles();

            ApplyTheme(settings.GetEnum(SettingKeys.Theme, AppTheme.Dark));

            // Optional first-run welcome (user can skip AI setup immediately)
            if (!settings.GetBool(SettingKeys.FirstRunCompleted, false))
            {
                var welcome = new FirstRunWindow(settings);
                welcome.ShowDialog();
                await settings.SetAsync(SettingKeys.FirstRunCompleted, "true");
                ApplyTheme(settings.GetEnum(SettingKeys.Theme, AppTheme.Dark));
            }

            // Re-sync orchestrator with any choices made on first-run screen
            var orch = Services.GetRequiredService<IAIOrchestrator>();
            bool aiEnabled = settings.GetBool(SettingKeys.AIEnabled, true);
            orch.SetActiveProvider(aiEnabled ? settings.GetEnum(SettingKeys.AIProvider, AIProviderType.Ollama) : AIProviderType.None);
            orch.ActiveModel = settings.Get(SettingKeys.AIModel, string.Empty);

            bool startPrivate = e.Args.Any(a => a.Equals("--private", StringComparison.OrdinalIgnoreCase));
            var main = OpenBrowserWindow(startPrivate);
            MainWindow = main;
            main.Show();

            Log.Information("AI Browser By Bipin v{Version} started (private={Private})", AppConstants.Version, startPrivate);
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Fatal startup error");
            MessageBox.Show(
                $"AI Browser By Bipin could not start:\n\n{ex.Message}",
                AppConstants.FullTitle,
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    public static MainWindow OpenBrowserWindow(bool isPrivate = false, string? initialUrl = null)
    {
        var window = new MainWindow(Services, isPrivate, initialUrl);
        return window;
    }

    public static void ApplyTheme(AppTheme theme)
    {
        var dictPath = theme == AppTheme.Light ? "Themes/LightTheme.xaml" : "Themes/DarkTheme.xaml";
        var merged = Current.Resources.MergedDictionaries;
        if (merged.Count > 0)
        {
            merged[0] = new ResourceDictionary { Source = new Uri(dictPath, UriKind.Relative) };
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Log.Information("AI Browser By Bipin shutting down.");
        Log.CloseAndFlush();
        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error(e.Exception, "Unhandled UI exception");
        MessageBox.Show(
            $"An unexpected error occurred:\n{e.Exception.Message}\n\nThe error has been logged safely.",
            AppConstants.FullTitle,
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
        e.Handled = true;
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
            Log.Fatal(ex, "Unhandled domain exception");
    }
}
