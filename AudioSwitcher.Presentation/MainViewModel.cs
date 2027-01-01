using System;
using System.IO;
using System.Linq;
using System.Threading;
using FortyOne.AudioSwitcher;

namespace AudioSwitcher.Presentation
{
    public sealed class MainViewModel : ObservableObject, IDisposable
    {
        private readonly IDispatcher dispatcher;
        private readonly string appDataDirectory;
        private readonly string appSettingsPath;
        private readonly AppSettingsData appSettings;
        private readonly RoutingEngine engine;
        private readonly IWindowsAudioAdapter audioAdapter;
        private readonly bool routingEnabled;
        private Timer? updateTimer;
        private RoutingView? lastView;
        private bool disposed;

        public MainViewModel(
            string appDataDirectory,
            IDispatcher dispatcher,
            IWindowsAudioAdapter? audioAdapter = null,
            IMicrophoneSourceAdapter? broadcastAdapter = null,
            ISessionDetector? sessionDetector = null,
            IUpdateService? updateService = null,
            bool startBackgroundRouting = true,
            Action<string>? onThemeChanged = null,
            Action? onHotKeysChanged = null)
        {
            this.appDataDirectory = appDataDirectory;
            this.dispatcher = dispatcher;
            this.routingEnabled = startBackgroundRouting;
            Directory.CreateDirectory(appDataDirectory);

            appSettingsPath = Path.Combine(appDataDirectory, "AudioSwitcher.json");
            var appLoad = ConfigStore.LoadAppSettings(appSettingsPath);
            appSettings = appLoad.Value;

            this.audioAdapter = audioAdapter ?? new WindowsAudioAdapter();
            engine = new RoutingEngine(appDataDirectory, this.audioAdapter, broadcastAdapter, sessionDetector);

            var initialRouting = engine.GetSettingsSnapshot();
            var updates = updateService ?? new VelopackUpdateService(appDataDirectory);

            Overview = new OverviewViewModel(
                enabled =>
                {
                    var snap = engine.GetSettingsSnapshot();
                    snap.Enabled = enabled;
                    engine.SaveGeneralSettings(snap);
                    GeneralRouting?.SetAutomaticRoutingFromOutside(enabled);
                    TriggerIfRunning();
                },
                () => TriggerIfRunning());
            Overview.SyncFromSettings(initialRouting);

            GeneralRouting = new GeneralRoutingViewModel(
                initialRouting,
                next =>
                {
                    engine.SaveGeneralSettings(next);
                    Overview.SyncFromSettings(next);
                    Integrations?.SyncUseBroadcastFromOutside(next.UseBroadcast);
                    TriggerIfRunning();
                },
                () => engine.GetSettingsSnapshot());

            Devices = new DevicesViewModel(
                this.audioAdapter,
                () => appSettings,
                SaveAppSettings,
                () => TriggerIfRunning());

            ApplicationRouting = new ApplicationRoutingViewModel(
                initialRouting.ApplicationRules,
                rules =>
                {
                    engine.SaveApplicationRules(rules);
                    TriggerIfRunning();
                },
                () => engine.GetSettingsSnapshot().ApplicationRules,
                (app, dir) => engine.ReleaseOwnedApplicationRoute(app, dir));

            Integrations = new IntegrationsViewModel(
                initialRouting.UseBroadcast,
                enabled =>
                {
                    var snap = engine.GetSettingsSnapshot();
                    snap.UseBroadcast = enabled;
                    engine.SaveGeneralSettings(snap);
                    GeneralRouting.SetUseBroadcastFromOutside(enabled);
                    TriggerIfRunning();
                });

            Settings = new SettingsViewModel(
                appSettings,
                SaveAppSettings,
                updates,
                onThemeChanged,
                onHotKeysChanged,
                () => { if (lastView != null) Devices.ApplySnapshot(lastView.DevicesSnapshot); });

            Diagnostics = new DiagnosticsViewModel(appDataDirectory);

            engine.RoutingUpdated += OnRoutingUpdated;
            engine.DiagnosticLogged += line => dispatcher.Enqueue(() => Diagnostics.AppendRoutingLog(line));

            if (startBackgroundRouting)
            {
                ApplyStartupDevices();
                engine.Start(dueTimeMs: 500, periodMs: 5000);
            }
            else
            {
                try { Devices.ApplySnapshot(engine.ReadDeviceSnapshot()); }
                catch { }
            }

            if (updates.IsInstalled && appSettings.CheckForUpdatesOnStartup)
            {
                var periodMs = appSettings.PollForUpdates > 0
                    ? (long)appSettings.PollForUpdates * 60_000L
                    : Timeout.Infinite;
                updateTimer = new Timer(_ => _ = Settings.CheckForUpdatesAsync(), null, 5000, periodMs);
            }
        }

        public AppSettingsData AppSettings => appSettings;
        public RoutingEngine Engine => engine;
        public OverviewViewModel Overview { get; }
        public GeneralRoutingViewModel GeneralRouting { get; }
        public DevicesViewModel Devices { get; }
        public ApplicationRoutingViewModel ApplicationRouting { get; }
        public IntegrationsViewModel Integrations { get; }
        public SettingsViewModel Settings { get; }
        public DiagnosticsViewModel Diagnostics { get; }

        private void TriggerIfRunning() { if (routingEnabled) engine.TriggerCheckNow(); }

        public void EvaluateNowSync()
        {
            engine.EvaluateOnce();
        }

        public void SaveAppSettings()
        {
            ConfigStore.SaveAppSettings(appSettingsPath, appSettings);
        }

        private void OnRoutingUpdated(RoutingView view)
        {
            dispatcher.Enqueue(() =>
            {
                lastView = view;
                Overview.ApplyUpdate(view);
                GeneralRouting.ApplyLiveStatus(view);
                Devices.ApplySnapshot(view.DevicesSnapshot);
                ApplicationRouting.ApplyLiveStatus(view);
                Integrations.ApplyUpdate(view);
                Diagnostics.ApplyUpdate(view);
            });
        }

        private void ApplyStartupDevices()
        {
            try
            {
                if (appSettings.StartupPlaybackDeviceID == Guid.Empty && appSettings.StartupRecordingDeviceID == Guid.Empty) return;
                var devices = audioAdapter.ReadDevices();
                TryApplyStartup(devices, "Render", appSettings.StartupPlaybackDeviceID);
                TryApplyStartup(devices, "Capture", appSettings.StartupRecordingDeviceID);
            }
            catch { }
        }

        private void TryApplyStartup(System.Collections.Generic.List<System.Collections.Generic.Dictionary<string, string>> devices, string direction, Guid targetId)
        {
            if (targetId == Guid.Empty) return;
            var match = devices.FirstOrDefault(d =>
                RoutingEngine.Value(d, "Direction") == direction &&
                RoutingEngine.Value(d, "Device State") == "Active" &&
                RoutingEngine.Value(d, "Item ID").EndsWith("{" + targetId.ToString() + "}", StringComparison.OrdinalIgnoreCase));
            if (match == null) return;
            var endpointId = RoutingEngine.Value(match, "Item ID");
            if (audioAdapter is WindowsAudioAdapter native)
            {
                native.SetDefaultRole(endpointId, 0);
                native.SetDefaultRole(endpointId, 1);
                if (appSettings.DualSwitchMode) native.SetDefaultRole(endpointId, 2);
            }
            else
            {
                audioAdapter.SetDefault(endpointId);
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            updateTimer?.Dispose();
            engine.Dispose();
        }
    }
}
