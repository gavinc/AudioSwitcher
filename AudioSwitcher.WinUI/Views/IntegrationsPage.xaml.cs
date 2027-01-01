using AudioSwitcher.Presentation;
using Microsoft.UI.Xaml.Controls;

namespace AudioSwitcher.WinUI.Views;

public sealed partial class IntegrationsPage : Page
{
    public IntegrationsPage(IntegrationsViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
