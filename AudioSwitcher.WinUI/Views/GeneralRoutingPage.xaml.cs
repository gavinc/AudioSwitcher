using AudioSwitcher.Presentation;
using Microsoft.UI.Xaml.Controls;

namespace AudioSwitcher.WinUI.Views;

public sealed partial class GeneralRoutingPage : Page
{
    public GeneralRoutingPage(GeneralRoutingViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        ConditionBox.ItemsSource = GeneralRoutingViewModel.SupportedConditions;
        PlaybackBox.ItemsSource = viewModel.AvailablePlaybackDevices;
        MicrophoneBox.ItemsSource = viewModel.AvailableMicrophoneDevices;
        StandardPlaybackBox.ItemsSource = viewModel.AvailablePlaybackDevices;
        StandardMicBox.ItemsSource = viewModel.AvailableMicrophoneDevices;
    }
}
