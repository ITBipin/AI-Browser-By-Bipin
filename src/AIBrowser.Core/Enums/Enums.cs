namespace AIBrowser.Core.Enums;

public enum AIProviderType
{
    None = 0,
    Ollama = 1,
    OpenAI = 2,
    AzureOpenAI = 3
}

public enum AssistantMode
{
    Ask = 0,
    Agent = 1
}

public enum AIMessageRole
{
    System = 0,
    User = 1,
    Assistant = 2,
    Tool = 3
}

public enum DownloadState
{
    InProgress = 0,
    Paused = 1,
    Completed = 2,
    Interrupted = 3,
    Cancelled = 4,
    Failed = 5
}

public enum ActionPermissionLevel
{
    SafeReadOnly = 0,
    StandardBrowser = 1,
    RequiresConfirmation = 2,
    Blocked = 3
}

public enum ActionExecutionStatus
{
    Planned = 0,
    AwaitingApproval = 1,
    Approved = 2,
    Rejected = 3,
    Executing = 4,
    Succeeded = 5,
    Failed = 6,
    Cancelled = 7,
    Blocked = 8
}

public enum PermissionDecision
{
    Deny = 0,
    Allow = 1,
    Prompt = 2
}

public enum BrowserPermissionKind
{
    Microphone = 0,
    Camera = 1,
    Geolocation = 2,
    Notifications = 3,
    ClipboardRead = 4,
    Autoplay = 5,
    MidiSysex = 6,
    Unknown = 99
}

public enum SecurityState
{
    Unknown = 0,
    Internal = 1,
    Secure = 2,
    Insecure = 3,
    MixedOrWarning = 4
}

public enum StartupBehavior
{
    NewTab = 0,
    HomePage = 1,
    RestoreSession = 2
}

public enum AppTheme
{
    Dark = 0,
    Light = 1
}
