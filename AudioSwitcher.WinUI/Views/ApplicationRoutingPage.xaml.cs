using AudioSwitcher.Presentation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AudioSwitcher.WinUI.Views;

public sealed partial class ApplicationRoutingPage : Page
{
    private readonly ApplicationRoutingViewModel viewModel;

    public ApplicationRoutingPage(ApplicationRoutingViewModel viewModel)
    {
        this.viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        AppConditionBox.ItemsSource = ApplicationRoutingViewModel.SupportedConditions;
        AppDirectionBox.ItemsSource = ApplicationRoutingViewModel.SupportedDirections;
    }

    private void ReleaseOwned_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is OwnedAppRouteItemViewModel item)
            viewModel.ReleaseOwnedRouteCommand.Execute(item);
    }
}
