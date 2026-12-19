using AIBrowser.AI.AgentMode;
using AIBrowser.AI.AskMode;
using AIBrowser.AI.AzureOpenAI;
using AIBrowser.AI.Context;
using AIBrowser.AI.Ollama;
using AIBrowser.AI.OpenAI;
using AIBrowser.AI.Orchestration;
using AIBrowser.AI.Providers;
using AIBrowser.AI.Research;
using AIBrowser.Core.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace AIBrowser.AI;

public static class AIServiceRegistration
{
    public static IServiceCollection AddAIBrowserAI(this IServiceCollection services)
    {
        services.AddSingleton<HttpClient>(_ => new HttpClient { Timeout = TimeSpan.FromMinutes(3) });
        services.AddSingleton<IAIProvider, DisabledAIProvider>();
        services.AddSingleton<IAIProvider, OllamaProvider>();
        services.AddSingleton<IAIProvider, OpenAIProvider>();
        services.AddSingleton<IAIProvider, AzureOpenAIProvider>();

        services.AddSingleton<IAIResponseStreamService, AIResponseStreamService>();
        services.AddSingleton<IAIOrchestrator, AIOrchestrator>();
        services.AddSingleton<IPageContextExtractor, PageContextExtractor>();
        services.AddSingleton<IPageSummarizer, PageSummarizer>();
        services.AddSingleton<IAIResearchService, AIResearchService>();
        services.AddSingleton<IAIActionPlanner, AIActionPlanner>();
        services.AddSingleton<IAIActionExecutor, AIActionExecutor>();

        return services;
    }
}
