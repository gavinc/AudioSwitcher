using AudioSwitcher.Presentation;
using Microsoft.UI.Xaml.Controls;

namespace AudioSwitcher.WinUI.Views;

public sealed partial class SettingsPage : Page
{
    public SettingsPage(SettingsViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        ThemeBox.ItemsSource = SettingsViewModel.SupportedThemes;
    }
}
