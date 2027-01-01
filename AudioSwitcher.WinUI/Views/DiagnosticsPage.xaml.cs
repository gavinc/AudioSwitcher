using System.Diagnostics;
using AudioSwitcher.Presentation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace AudioSwitcher.WinUI.Views;

public sealed partial class DiagnosticsPage : Page
{
    private readonly DiagnosticsViewModel viewModel;

    public DiagnosticsPage(DiagnosticsViewModel viewModel)
    {
        this.viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
    }

    private void CopySummary_Click(object sender, RoutedEventArgs e)
    {
        var dp = new DataPackage();
        dp.SetText(viewModel.BuildDiagnosticsSummary(includeDeviceNames: false));
        Clipboard.SetContent(dp);
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", viewModel.SettingsDirectory) { UseShellExecute = true });
        }
        catch { }
    }
}
