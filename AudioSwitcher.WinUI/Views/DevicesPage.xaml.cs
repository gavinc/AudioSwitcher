using AudioSwitcher.Presentation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AudioSwitcher.WinUI.Views;

public sealed partial class DevicesPage : Page
{
    private readonly DevicesViewModel viewModel;

    public DevicesPage(DevicesViewModel viewModel)
    {
        this.viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
    }

    private void SetDefault_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is DeviceItemViewModel dev)
            viewModel.SetDefaultCommand.Execute(dev);
    }

    private void ToggleFav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is DeviceItemViewModel dev)
            viewModel.ToggleFavouriteCommand.Execute(dev);
    }
}
