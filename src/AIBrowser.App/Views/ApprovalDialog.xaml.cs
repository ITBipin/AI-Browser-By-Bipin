using System.Windows;
using AIBrowser.Core.Models;

namespace AIBrowser.App.Views;

public partial class ApprovalDialog : Window
{
    public ApprovalDialog(AgentActionDefinition definition, AgentActionRequest request, string reason)
    {
        InitializeComponent();
        ActionTitleText.Text = $"{definition.DisplayName} ({definition.ActionId})";
        ReasonText.Text = reason;

        var lines = new List<string> { request.Description };
        foreach (var (k, v) in request.Parameters)
            lines.Add($"• {k}: {v}");
        DetailsText.Text = string.Join("\n", lines);
    }

    private void OnApproveClick(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void OnDenyClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
