using AIBrowser.Core.Interfaces;
using AIBrowser.Infrastructure.Configuration;
using AIBrowser.Infrastructure.Credentials;
using AIBrowser.Infrastructure.Persistence;
using AIBrowser.Infrastructure.Persistence.Repositories;
using AIBrowser.Shared.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AIBrowser.Infrastructure;

public static class InfrastructureServiceRegistration
{
    public static IServiceCollection AddAIBrowserInfrastructure(this IServiceCollection services, string? databasePath = null)
    {
        string dbPath = databasePath ?? AppConstants.DatabasePath;
        Directory.CreateDirectory(Path.GetDirectoryName(dbPath) ?? AppConstants.AppDataFolder);

        services.AddDbContextFactory<AIBrowserDbContext>(options =>
            options.UseSqlite($"Data Source={dbPath}"));

        services.AddSingleton<IDatabaseMaintenanceService, DatabaseMaintenanceService>();
        services.AddSingleton<ISettingsService, SettingsService>();
        services.AddSingleton<ICredentialVault, DpapiCredentialVault>();
        services.AddSingleton<IBookmarkRepository, BookmarkRepository>();
        services.AddSingleton<IHistoryRepository, HistoryRepository>();
        services.AddSingleton<IDownloadRepository, DownloadRepository>();
        services.AddSingleton<IAIConversationService, AIConversationService>();
        services.AddSingleton<IResearchNoteRepository, ResearchNoteRepository>();
        services.AddSingleton<IAgentAuditRepository, AgentAuditRepository>();

        return services;
    }
}
