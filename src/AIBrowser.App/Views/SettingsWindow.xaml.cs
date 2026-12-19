using System.Windows;
using System.Windows.Controls;
using AIBrowser.AI.AzureOpenAI;
using AIBrowser.AI.OpenAI;
using AIBrowser.Browser.WebView;
using AIBrowser.Core.Enums;
using AIBrowser.Core.Interfaces;
using AIBrowser.Infrastructure.Logging;
using AIBrowser.Shared.Constants;
using AIBrowser.Shared.DTOs;
using Microsoft.Win32;

namespace AIBrowser.App.Views;

public partial class SettingsWindow : Window
{
    private readonly ISettingsService _settings;
    private readonly ICredentialVault _vault;
    private readonly IAIOrchestrator _orchestrator;
    private readonly IDatabaseMaintenanceService _dbMaint;

    public SettingsWindow(
        ISettingsService settings,
        ICredentialVault vault,
        IAIOrchestrator orchestrator,
        IDatabaseMaintenanceService dbMaint)
    {
        InitializeComponent();
        _settings = settings;
        _vault = vault;
        _orchestrator = orchestrator;
        _dbMaint = dbMaint;

        Loaded += async (_, _) => await LoadValuesAsync();
    }

    private async Task LoadValuesAsync()
    {
        SearchEngineCombo.ItemsSource = SearchEngineInfo.BuiltIn;
        string engineId = _settings.Get(SettingKeys.SearchEngineId, AppConstants.DefaultSearchEngineId);
        SearchEngineCombo.SelectedItem = SearchEngineInfo.GetById(engineId);

        HomePageBox.Text = _settings.Get(SettingKeys.HomePage, AppConstants.DefaultHomePage);
        DownloadDirBox.Text = _settings.Get(SettingKeys.DownloadDirectory, AppConstants.DefaultDownloadFolder);
        RestoreSessionCheck.IsChecked = _settings.GetBool(SettingKeys.RestoreSession, false);
        ConfirmCloseTabsCheck.IsChecked = _settings.GetBool(SettingKeys.ConfirmCloseMultipleTabs, true);
        ShowBookmarksBarCheck.IsChecked = _settings.GetBool(SettingKeys.ShowBookmarksBar, true);

        string theme = _settings.Get(SettingKeys.Theme, nameof(AppTheme.Dark));
        SelectComboByTag(ThemeCombo, theme);
        ZoomBox.Text = (_settings.GetDouble(SettingKeys.DefaultZoom, 1.0) * 100).ToString("F0");
        ShowClockCheck.IsChecked = _settings.GetBool(SettingKeys.ShowClockOnNewTab, true);

        AllowMicCheck.IsChecked = _settings.GetBool(SettingKeys.AllowMicrophone, false);
        AllowCameraCheck.IsChecked = _settings.GetBool(SettingKeys.AllowCamera, false);
        AllowGeoCheck.IsChecked = _settings.GetBool(SettingKeys.AllowGeolocation, false);
        AllowNotifCheck.IsChecked = _settings.GetBool(SettingKeys.AllowNotifications, false);

        AIEnabledCheck.IsChecked = _settings.GetBool(SettingKeys.AIEnabled, true);
        SelectComboByTag(AIProviderCombo, _settings.Get(SettingKeys.AIProvider, nameof(AIProviderType.Ollama)));
        MaxContextBox.Text = _settings.GetInt(SettingKeys.AIMaxContextChars, AppConstants.DefaultMaxContextChars).ToString();
        StreamingCheck.IsChecked = _settings.GetBool(SettingKeys.AIStreaming, true);
        AutoContextCheck.IsChecked = _settings.GetBool(SettingKeys.AIAutoIncludePageContext, true);
        CloudConsentCheck.IsChecked = _settings.GetBool(SettingKeys.AICloudConsentGranted, false);

        OllamaEndpointBox.Text = _settings.Get(SettingKeys.OllamaEndpoint, AppConstants.DefaultOllamaEndpoint);
        OpenAIEndpointBox.Text = _settings.Get(SettingKeys.OpenAIEndpoint, AppConstants.DefaultOpenAIEndpoint);
        AzureEndpointBox.Text = _settings.Get(SettingKeys.AzureEndpoint, string.Empty);
        AzureDeploymentBox.Text = _settings.Get(SettingKeys.AzureDeployment, string.Empty);
        AzureApiVersionBox.Text = _settings.Get(SettingKeys.AzureApiVersion, AppConstants.DefaultAzureApiVersion);

        bool hasOpenAI = await _vault.HasSecretAsync(OpenAIProvider.SecretKeyName);
        OpenAIKeyStatusText.Text = hasOpenAI ? "Key status: Stored securely in Windows DPAPI vault." : "Key status: Not configured.";

        bool hasAzure = await _vault.HasSecretAsync(AzureOpenAIProvider.SecretKeyName);
        AzureKeyStatusText.Text = hasAzure ? "Key status: Stored securely in Windows DPAPI vault." : "Key status: Not configured.";

        VersionText.Text = $"Version {AppConstants.Version}";
        var wv = WebView2RuntimeChecker.Check();
        RuntimeText.Text = wv.Message;
    }

    private static void SelectComboByTag(ComboBox combo, string tag)
    {
        foreach (ComboBoxItem item in combo.Items)
        {
            if (string.Equals(item.Tag?.ToString(), tag, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedItem = item;
                return;
            }
        }
        if (combo.Items.Count > 0)
            combo.SelectedIndex = 0;
    }

    private async void OnTestOllama(object sender, RoutedEventArgs e)
    {
        OllamaStatusText.Text = "Checking...";
        await _settings.SetAsync(SettingKeys.OllamaEndpoint, OllamaEndpointBox.Text.Trim());
        var status = await _orchestrator.GetProvider(AIProviderType.Ollama).CheckAvailabilityAsync();
        OllamaStatusText.Text = status.Message;
    }

    private async void OnClearHistory(object sender, RoutedEventArgs e)
    {
        await _dbMaint.ClearAllBrowsingDataAsync(history: true, downloads: false, aiConversations: false);
        MessageBox.Show("Browsing history cleared.", AppConstants.FullTitle, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async void OnClearAI(object sender, RoutedEventArgs e)
    {
        await _dbMaint.ClearAllBrowsingDataAsync(history: false, downloads: false, aiConversations: true);
        MessageBox.Show("AI conversations cleared.", AppConstants.FullTitle, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async void OnBackupDb(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Filter = "SQLite Database (*.db)|*.db",
            FileName = $"aibrowser-backup-{DateTime.Now:yyyyMMdd}.db"
        };
        if (dlg.ShowDialog() == true)
        {
            await _dbMaint.BackupDatabaseAsync(dlg.FileName);
            MessageBox.Show("Database backup completed.", AppConstants.FullTitle, MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void OnClearLogs(object sender, RoutedEventArgs e)
    {
        LoggingSetup.ClearLogs();
        MessageBox.Show("Old log files cleared.", AppConstants.FullTitle, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async void OnSaveClick(object sender, RoutedEventArgs e)
    {
        double zoomPct = double.TryParse(ZoomBox.Text, out var z) ? Math.Clamp(z, 50, 250) : 100;
        int maxCtx = int.TryParse(MaxContextBox.Text, out var mc) ? Math.Clamp(mc, 2000, 120000) : AppConstants.DefaultMaxContextChars;
        string themeTag = (ThemeCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? nameof(AppTheme.Dark);
        string providerTag = (AIProviderCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? nameof(AIProviderType.Ollama);

        var values = new Dictionary<string, string>
        {
            [SettingKeys.SearchEngineId] = (SearchEngineCombo.SelectedItem as SearchEngineInfo)?.Id ?? AppConstants.DefaultSearchEngineId,
            [SettingKeys.HomePage] = HomePageBox.Text.Trim(),
            [SettingKeys.DownloadDirectory] = DownloadDirBox.Text.Trim(),
            [SettingKeys.RestoreSession] = (RestoreSessionCheck.IsChecked == true).ToString(),
            [SettingKeys.ConfirmCloseMultipleTabs] = (ConfirmCloseTabsCheck.IsChecked == true).ToString(),
            [SettingKeys.ShowBookmarksBar] = (ShowBookmarksBarCheck.IsChecked == true).ToString(),
            [SettingKeys.Theme] = themeTag,
            [SettingKeys.DefaultZoom] = (zoomPct / 100d).ToString("F2", System.Globalization.CultureInfo.InvariantCulture),
            [SettingKeys.ShowClockOnNewTab] = (ShowClockCheck.IsChecked == true).ToString(),
            [SettingKeys.AllowMicrophone] = (AllowMicCheck.IsChecked == true).ToString(),
            [SettingKeys.AllowCamera] = (AllowCameraCheck.IsChecked == true).ToString(),
            [SettingKeys.AllowGeolocation] = (AllowGeoCheck.IsChecked == true).ToString(),
            [SettingKeys.AllowNotifications] = (AllowNotifCheck.IsChecked == true).ToString(),
            [SettingKeys.AIEnabled] = (AIEnabledCheck.IsChecked == true).ToString(),
            [SettingKeys.AIProvider] = providerTag,
            [SettingKeys.AIMaxContextChars] = maxCtx.ToString(),
            [SettingKeys.AIStreaming] = (StreamingCheck.IsChecked == true).ToString(),
            [SettingKeys.AIAutoIncludePageContext] = (AutoContextCheck.IsChecked == true).ToString(),
            [SettingKeys.AICloudConsentGranted] = (CloudConsentCheck.IsChecked == true).ToString(),
            [SettingKeys.OllamaEndpoint] = OllamaEndpointBox.Text.Trim(),
            [SettingKeys.OpenAIEndpoint] = OpenAIEndpointBox.Text.Trim(),
            [SettingKeys.AzureEndpoint] = AzureEndpointBox.Text.Trim(),
            [SettingKeys.AzureDeployment] = AzureDeploymentBox.Text.Trim(),
            [SettingKeys.AzureApiVersion] = AzureApiVersionBox.Text.Trim()
        };

        await _settings.SetManyAsync(values);

        if (!string.IsNullOrWhiteSpace(OpenAIKeyBox.Password))
            await _vault.SetSecretAsync(OpenAIProvider.SecretKeyName, OpenAIKeyBox.Password.Trim());

        if (!string.IsNullOrWhiteSpace(AzureKeyBox.Password))
            await _vault.SetSecretAsync(AzureOpenAIProvider.SecretKeyName, AzureKeyBox.Password.Trim());

        var theme = Enum.TryParse<AppTheme>(themeTag, true, out var parsedTheme) ? parsedTheme : AppTheme.Dark;
        App.ApplyTheme(theme);

        bool aiEnabled = AIEnabledCheck.IsChecked == true;
        var providerType = Enum.TryParse<AIProviderType>(providerTag, true, out var pt) ? pt : AIProviderType.Ollama;
        _orchestrator.SetActiveProvider(aiEnabled ? providerType : AIProviderType.None);

        DialogResult = true;
        Close();
    }
}
