using System.Windows;
using AIBrowser.Core.Enums;
using AIBrowser.Core.Interfaces;
using AIBrowser.Shared.Constants;
using AIBrowser.Shared.DTOs;

namespace AIBrowser.App.Views;

public partial class FirstRunWindow : Window
{
    private readonly ISettingsService _settings;

    public FirstRunWindow(ISettingsService settings)
    {
        InitializeComponent();
        _settings = settings;
        SearchEngineCombo.ItemsSource = SearchEngineInfo.BuiltIn;
        SearchEngineCombo.SelectedIndex = 0;
    }

    private async void OnStartClick(object sender, RoutedEventArgs e)
    {
        var values = new Dictionary<string, string>();
        if (SearchEngineCombo.SelectedItem is SearchEngineInfo engine)
            values[SettingKeys.SearchEngineId] = engine.Id;

        values[SettingKeys.Theme] = LightRadio.IsChecked == true ? nameof(AppTheme.Light) : nameof(AppTheme.Dark);

        if (SkipAIRadio.IsChecked == true)
        {
            values[SettingKeys.AIEnabled] = "false";
            values[SettingKeys.AIProvider] = nameof(AIProviderType.None);
        }
        else if (OllamaRadio.IsChecked == true)
        {
            values[SettingKeys.AIEnabled] = "true";
            values[SettingKeys.AIProvider] = nameof(AIProviderType.Ollama);
            values[SettingKeys.OllamaEndpoint] = AppConstants.DefaultOllamaEndpoint;
        }
        else
        {
            values[SettingKeys.AIEnabled] = "true";
            values[SettingKeys.AIProvider] = nameof(AIProviderType.OpenAI);
        }

        values[SettingKeys.FirstRunCompleted] = "true";
        await _settings.SetManyAsync(values);
        DialogResult = true;
        Close();
    }
}
