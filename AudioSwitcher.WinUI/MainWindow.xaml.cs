using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using AudioSwitcher.Presentation;
using AudioSwitcher.WinUI.Interop;
using AudioSwitcher.WinUI.Views;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Graphics;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;
using WinRT.Interop;

namespace AudioSwitcher.WinUI;

public sealed partial class MainWindow : Window
{
    private readonly MainViewModel viewModel;
    private readonly IntPtr hwnd;
    private readonly AppWindow appWindow;
    private readonly TrayIconService? trayIcon;
    private bool allowClose;

    public MainWindow(MainViewModel viewModel)
    {
        this.viewModel = viewModel;
        InitializeComponent();

        hwnd = WindowNative.GetWindowHandle(this);
        var windowId = Win32Interop.GetWindowIdFromWindow(hwnd);
        appWindow = AppWindow.GetFromWindowId(windowId);

        var width = Math.Clamp(viewModel.AppSettings.WindowWidth, 880, 2400);
        var height = Math.Clamp(viewModel.AppSettings.WindowHeight, 600, 1600);
        appWindow.Resize(new SizeInt32(width, height));

        var iconPath = Path.Combine(AppContext.BaseDirectory, "AudioSwitcher.ico");
        Win32WindowHelper.SetIcon(hwnd, iconPath);

        if (string.IsNullOrEmpty(Program.Options.SmokeOutputFile))
        {
            trayIcon = new TrayIconService(viewModel, iconPath, ShowAndFocus, ExitApplication);
            viewModel.Overview.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(OverviewViewModel.Summary))
                    trayIcon.UpdateTooltip("AudioSwitcher — " + viewModel.Overview.Summary);
                else
                    trayIcon.RefreshDeviceIcon();
            };
            viewModel.Settings.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(SettingsViewModel.ShowDPDeviceIconInTray))
                    trayIcon.RefreshDeviceIcon();
            };
        }

        ApplyTheme(viewModel.AppSettings.Theme);
        appWindow.Closing += OnAppWindowClosing;
        Closed += (_, _) => trayIcon?.Dispose();

        NavView.SelectedItem = NavView.MenuItems[0];
        NavigateTo("overview");

        RootGrid.Loaded += OnRootLoaded;
    }

    private async void OnRootLoaded(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(Program.Options.SmokeOutputFile))
        {
            await Task.Delay(300);
            var dir = Path.GetDirectoryName(Program.Options.SmokeOutputFile);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(
                Program.Options.SmokeOutputFile,
                $"LOADED|{Environment.OSVersion}|{RuntimeInformation.FrameworkDescription}|ActualWidth={RootGrid.ActualWidth}|Summary={viewModel.Overview.Summary}");
            ExitApplication();
        }
        if (!string.IsNullOrEmpty(Program.Options.ScreenshotDirectory))
        {
            await CaptureScreenshotsAsync(Program.Options.ScreenshotDirectory);
            ExitApplication();
        }
    }

    private async Task CaptureScreenshotsAsync(string dir)
    {
        Directory.CreateDirectory(dir);
        var pages = new[] { ("01-overview", "overview", 0), ("02-general-routing", "routing", 1), ("03-devices", "devices", 2), ("04-app-routing", "apps", 3), ("05-integrations", "integrations", 4), ("06-diagnostics", "diagnostics", 5), ("07-settings", "settings", -1) };
        foreach (var (name, tag, idx) in pages)
        {
            if (idx >= 0) NavView.SelectedItem = NavView.MenuItems[idx];
            else NavView.SelectedItem = NavView.FooterMenuItems[0];
            NavigateTo(tag);
            await Task.Delay(450);
            var rtb = new RenderTargetBitmap();
            await rtb.RenderAsync(RootGrid);
            var pixels = (await rtb.GetPixelsAsync()).ToArray();
            var outPath = Path.Combine(dir, name + ".png");
            using var stream = File.Create(outPath).AsRandomAccessStream();
            var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
            encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)rtb.PixelWidth, (uint)rtb.PixelHeight, 96, 96, pixels);
            await encoder.FlushAsync();
        }
    }

    public void ApplyTheme(string theme)
    {
        var elementTheme = theme switch
        {
            "Light" => ElementTheme.Light,
            "Dark" => ElementTheme.Dark,
            _ => ElementTheme.Default
        };
        RootGrid.RequestedTheme = elementTheme;
        var isDark = elementTheme == ElementTheme.Dark ||
                     (elementTheme == ElementTheme.Default && RootGrid.ActualTheme == ElementTheme.Dark);
        Win32WindowHelper.SetDarkTitleBar(hwnd, isDark);
    }

    public void RefreshHotKeys() => trayIcon?.RefreshHotKeys();

    public void HideToTray() => Win32WindowHelper.Hide(hwnd);

    public void ShowAndFocus()
    {
        Win32WindowHelper.ShowAndActivate(hwnd);
        NavView.SelectedItem = NavView.MenuItems[1]; // Always make General routing discoverable on reopen
        NavigateTo("routing");
    }

    public void ExitApplication()
    {
        allowClose = true;
        SaveWindowSize();
        trayIcon?.Dispose();
        Close();
    }

    private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        SaveWindowSize();
        if (!allowClose && viewModel.AppSettings.CloseToTray)
        {
            args.Cancel = true;
            HideToTray();
        }
    }

    private void SaveWindowSize()
    {
        try
        {
            var size = appWindow.Size;
            if (size.Width >= 600 && size.Height >= 400)
            {
                viewModel.AppSettings.WindowWidth = size.Width;
                viewModel.AppSettings.WindowHeight = size.Height;
                viewModel.SaveAppSettings();
            }
        }
        catch { }
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer?.Tag is string tag) NavigateTo(tag);
    }

    public void NavigateTo(string tag)
    {
        Page page = tag switch
        {
            "routing" => new GeneralRoutingPage(viewModel.GeneralRouting),
            "devices" => new DevicesPage(viewModel.Devices),
            "apps" => new ApplicationRoutingPage(viewModel.ApplicationRouting),
            "integrations" => new IntegrationsPage(viewModel.Integrations),
            "diagnostics" => new DiagnosticsPage(viewModel.Diagnostics),
            "settings" => new SettingsPage(viewModel.Settings),
            _ => new OverviewPage(viewModel.Overview, () => { NavView.SelectedItem = NavView.MenuItems[1]; NavigateTo("routing"); })
        };
        ContentFrame.Content = page;
    }
}
