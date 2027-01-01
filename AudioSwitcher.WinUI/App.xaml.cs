using System;
using System.IO;
using System.Threading;
using AudioSwitcher.Presentation;
using FortyOne.AudioSwitcher;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace AudioSwitcher.WinUI;

internal sealed class WinUiDispatcher : IDispatcher
{
    private readonly DispatcherQueue queue;
    public WinUiDispatcher(DispatcherQueue queue) { this.queue = queue; }
    public void Enqueue(Action action)
    {
        if (queue.HasThreadAccess) action();
        else queue.TryEnqueue(() => action());
    }
}

public partial class App : Application
{
    private MainWindow? mainWindow;
    private MainViewModel? viewModel;
    private RegisteredWaitHandle? showEditorWait;

    public App()
    {
        InitializeComponent();
        UnhandledException += OnUnhandledException;
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var queue = DispatcherQueue.GetForCurrentThread();
        var dispatcher = new WinUiDispatcher(queue);

        viewModel = new MainViewModel(
            Program.Options.AppDataDirectory,
            dispatcher,
            startBackgroundRouting: !Program.Options.DisableBackgroundRouting,
            onThemeChanged: theme => mainWindow?.ApplyTheme(theme),
            onHotKeysChanged: () => mainWindow?.RefreshHotKeys());

        mainWindow = new MainWindow(viewModel);

        if (Program.ShowEditorEvent != null)
        {
            showEditorWait = ThreadPool.RegisterWaitForSingleObject(
                Program.ShowEditorEvent,
                (_, _) => dispatcher.Enqueue(() => mainWindow?.ShowAndFocus()),
                null,
                Timeout.Infinite,
                false);
        }

        mainWindow.Closed += (_, _) =>
        {
            showEditorWait?.Unregister(null);
            viewModel?.Dispose();
        };

        var startHidden = viewModel.AppSettings.StartMinimized
                          && string.IsNullOrEmpty(Program.Options.SmokeOutputFile)
                          && string.IsNullOrEmpty(Program.Options.ScreenshotDirectory);

        if (startHidden)
        {
            mainWindow.Activate();
            mainWindow.HideToTray();
        }
        else
        {
            mainWindow.Activate();
        }
    }

    private void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        try
        {
            var logPath = Path.Combine(Program.Options.AppDataDirectory, "Crash.log");
            Directory.CreateDirectory(Program.Options.AppDataDirectory);
            File.AppendAllText(logPath, $"{DateTime.Now:s} {e.Exception}{Environment.NewLine}");
        }
        catch { }
    }
}
