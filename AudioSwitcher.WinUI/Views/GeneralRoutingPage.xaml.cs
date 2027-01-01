using System;
using System.Collections.ObjectModel;
using System.Linq;
using AudioSwitcher.Presentation;
using Microsoft.UI.Xaml.Controls;

namespace AudioSwitcher.WinUI.Views;

public sealed partial class GeneralRoutingPage : Page
{
    private readonly GeneralRoutingViewModel viewModel;

    public GeneralRoutingPage(GeneralRoutingViewModel viewModel)
    {
        this.viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        ConditionBox.ItemsSource = GeneralRoutingViewModel.SupportedConditions;

        // Editable ComboBox.Text is not painted until the control is interacted with
        // (Windows App SDK editable ComboBox visual-state bug). AutoSuggestBox shows
        // the bound device name immediately and still allows typing or picking a device.
        WireDeviceBox(StandardPlaybackBox, viewModel.AvailablePlaybackDevices);
        WireDeviceBox(StandardMicBox, viewModel.AvailableMicrophoneDevices);
        WireDeviceBox(PlaybackBox, viewModel.AvailablePlaybackDevices);
        WireDeviceBox(MicrophoneBox, viewModel.AvailableMicrophoneDevices);
    }

    private static void WireDeviceBox(AutoSuggestBox box, ObservableCollection<string> devices)
    {
        box.ItemsSource = devices;
        box.GotFocus += (_, _) =>
        {
            box.ItemsSource = devices;
            box.IsSuggestionListOpen = devices.Count > 0;
        };
        box.TextChanged += (sender, args) =>
        {
            if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;
            var query = sender.Text ?? "";
            sender.ItemsSource = string.IsNullOrWhiteSpace(query)
                ? devices
                : devices.Where(d => d.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        };
        box.SuggestionChosen += (sender, args) =>
        {
            if (args.SelectedItem is string chosen)
                sender.Text = chosen;
        };
    }
}

