using System;
using AudioSwitcher.Presentation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AudioSwitcher.WinUI.Views;

public sealed partial class OverviewPage : Page
{
    private readonly Action onEditRules;

    public OverviewPage(OverviewViewModel viewModel, Action onEditRules)
    {
        this.onEditRules = onEditRules;
        InitializeComponent();
        DataContext = viewModel;
    }

    private void EditRules_Click(object sender, RoutedEventArgs e) => onEditRules();
}
