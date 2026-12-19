namespace AIBrowser.Shared.Constants;

public static class AppConstants
{
    public const string ProductName = "AI Browser";
    public const string BrandSignature = "By Bipin";
    public const string FullTitle = "AI Browser By Bipin";
    public const string AssistantName = "Bipin AI";
    public const string DeveloperName = "Bipin Bihari";
    public const string Version = "1.0.0";

    public const string DefaultHomePage = "aibrowser://newtab";
    public const string NewTabUrl = "aibrowser://newtab";
    public const string SettingsUrl = "aibrowser://settings";
    public const string AboutUrl = "aibrowser://about";
    public const string DefaultSearchEngineId = "duckduckgo";

    public const string DefaultOllamaEndpoint = "http://localhost:11434";
    public const string DefaultOpenAIEndpoint = "https://api.openai.com/v1";
    public const string DefaultAzureApiVersion = "2024-10-21";

    public const int DefaultMaxContextChars = 24000;
    public const int DefaultMaxContextTokens = 6000;
    public const int DefaultRequestTimeoutSeconds = 120;
    public const int MaxAgentSteps = 8;

    public static readonly string AppDataFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AIBrowserByBipin");

    public static readonly string DatabasePath = Path.Combine(AppDataFolder, "aibrowser.db");
    public static readonly string LogsFolder = Path.Combine(AppDataFolder, "logs");
    public static readonly string ProfilesFolder = Path.Combine(AppDataFolder, "profiles");
    public static readonly string DefaultProfileFolder = Path.Combine(ProfilesFolder, "default");
    public static readonly string CredentialsFilePath = Path.Combine(AppDataFolder, "vault.dat");
    public static readonly string DefaultDownloadFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        "Downloads");
}
