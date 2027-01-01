using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using FortyOne.AudioSwitcher;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Velopack;

namespace AudioSwitcher.WinUI;

internal sealed class LaunchOptions
{
    public string AppDataDirectory { get; init; } = "";
    public bool IsIsolatedTest { get; init; }
    public bool DisableBackgroundRouting { get; init; }
    public string? SmokeOutputFile { get; init; }
    public string? ScreenshotDirectory { get; init; }
}

internal static class Program
{
    private const string DefaultMutexName = @"Local\AudioSwitcher.Routing";
    private const string DefaultShowEventName = @"Local\AudioSwitcher.ShowEditor";
    private const string WindowTitle = "Audio Switcher - Routing";
    private const uint WmShowRoutingEditor = 0x8011;

    private static Mutex? instanceMutex;
    internal static EventWaitHandle? ShowEditorEvent { get; private set; }
    internal static LaunchOptions Options { get; private set; } = new();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string? className, string? title);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [STAThread]
    private static void Main(string[] args)
    {
        // 1. Velopack lifecycle hooks MUST run before mutex, UI or routing.
        VelopackApp.Build().Run();

        // 2. Headless updater diagnostics run without acquiring mutex or touching routing.
        if (ReleaseUpdates.RunDiagnostics(args)) return;

        // 3. Parse optional isolated-testing arguments.
        Options = ParseOptions(args);

        var suffix = Options.IsIsolatedTest ? "." + ShortHash(Options.AppDataDirectory) : "";
        var mutexName = DefaultMutexName + suffix;
        var eventName = DefaultShowEventName + suffix;

        // 4. Single-instance guard: exact same mutex & event names as v2.0.2 so old and new versions never both route.
        instanceMutex = new Mutex(true, mutexName, out var firstInstance);
        if (!firstInstance)
        {
            try
            {
                using var request = EventWaitHandle.OpenExisting(eventName);
                request.Set();
            }
            catch (WaitHandleCannotBeOpenedException) { }

            if (!Options.IsIsolatedTest)
            {
                var window = FindWindow(null, WindowTitle);
                if (window != IntPtr.Zero) PostMessage(window, WmShowRoutingEditor, IntPtr.Zero, IntPtr.Zero);
            }
            return;
        }

        ShowEditorEvent = new EventWaitHandle(false, EventResetMode.AutoReset, eventName);

        try
        {
            WinRT.ComWrappersSupport.InitializeComWrappers();
            Application.Start(p =>
            {
                var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
                SynchronizationContext.SetSynchronizationContext(context);
                _ = new App();
            });
        }
        finally
        {
            ShowEditorEvent?.Dispose();
            try { instanceMutex?.ReleaseMutex(); } catch { }
            instanceMutex?.Dispose();
        }
    }

    private static LaunchOptions ParseOptions(string[] args)
    {
        string? customDir = Environment.GetEnvironmentVariable("AUDIOSWITCHER_APPDATA");
        bool noRouting = false;
        string? smokeOut = null;
        string? shotDir = null;

        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--app-data" && i + 1 < args.Length) customDir = args[++i];
            else if (args[i] == "--no-routing") noRouting = true;
            else if (args[i] == "--smoke-exit" && i + 1 < args.Length) smokeOut = args[++i];
            else if (args[i] == "--screenshot-dir" && i + 1 < args.Length) shotDir = args[++i];
        }

        var isIsolated = !string.IsNullOrWhiteSpace(customDir);
        var appData = isIsolated
            ? Path.GetFullPath(customDir!)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AudioSwitcher");

        return new LaunchOptions
        {
            AppDataDirectory = appData,
            IsIsolatedTest = isIsolated,
            DisableBackgroundRouting = noRouting,
            SmokeOutputFile = smokeOut,
            ScreenshotDirectory = shotDir
        };
    }

    private static string ShortHash(string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value.ToLowerInvariant()));
        return Convert.ToHexString(bytes, 0, 4);
    }
}


