using System.Windows;

namespace AIBrowser.App.Views;

public partial class CloudConsentDialog : Window
{
    public bool RememberConsent => RememberCheck.IsChecked == true;

    public CloudConsentDialog(string providerName)
    {
        InitializeComponent();
        ProviderText.Text = $"Selected provider: {providerName}";
    }

    private void OnAllowClick(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
