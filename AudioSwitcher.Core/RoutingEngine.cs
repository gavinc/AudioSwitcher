using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;
using Newtonsoft.Json;

namespace FortyOne.AudioSwitcher
{
    public interface ISessionDetector
    {
        bool IsVirtualDesktopConnected();
        bool IsSteamStreaming();
        string GetProcessIdentity(string application);
        bool IsProcessRunning(string application);
    }

    public sealed class WindowsSessionDetector : ISessionDetector
    {
        private readonly string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;

        public bool IsVirtualDesktopConnected()
        {
            var processes = Process.GetProcessesByName("VirtualDesktop.Streamer");
            try
            {
                var ids = processes.Select(p => p.Id.ToString(CultureInfo.InvariantCulture)).ToArray();
                if (ids.Length == 0) return false;
                return RoutingEngine.HasVirtualDesktopStream(Run(Path.Combine(Environment.SystemDirectory, "netstat.exe"), "-ano -p TCP"), ids);
            }
            finally
            {
                foreach (var p in processes) p.Dispose();
            }
        }

        public bool IsSteamStreaming()
        {
            var sc = Process.GetProcessesByName("streaming_client");
            var sc64 = Process.GetProcessesByName("streaming_client64");
            try
            {
                if (sc.Length > 0 || sc64.Length > 0) return true;
            }
            finally
            {
                foreach (var p in sc) p.Dispose();
                foreach (var p in sc64) p.Dispose();
            }

#if NET10_0_OR_GREATER
            if (!OperatingSystem.IsWindows()) return false;
#endif
            var steamPath = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            var steamProcesses = Process.GetProcessesByName("steam");
            try
            {
                var steam = steamProcesses.FirstOrDefault();
                if (steamPath == null || steam == null) return false;
                var log = Path.Combine(steamPath, "logs", "streaming_log.txt");
                if (!File.Exists(log)) return false;
                using (var stream = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (stream.Length > 131072) stream.Seek(-131072, SeekOrigin.End);
                    using (var reader = new StreamReader(stream))
                    {
                        return RoutingEngine.HasSteamStream(reader.ReadToEnd(), steam.StartTime);
                    }
                }
            }
            finally
            {
                foreach (var p in steamProcesses) p.Dispose();
            }
        }

        public string GetProcessIdentity(string application)
        {
            var processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(application));
            var identities = new List<string>();
            foreach (var process in processes)
            {
                try { identities.Add(process.Id + ":" + process.StartTime.ToUniversalTime().Ticks); }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { identities.Add(process.Id.ToString(CultureInfo.InvariantCulture)); }
                finally { process.Dispose(); }
            }
            return string.Join(";", identities.OrderBy(id => id, StringComparer.Ordinal));
        }

        public bool IsProcessRunning(string application)
        {
            var processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(application));
            var running = processes.Length != 0;
            foreach (var process in processes) process.Dispose();
            return running;
        }

        private string Run(string executable, string arguments)
        {
            var path = Path.IsPathRooted(executable) ? executable : Path.Combine(baseDirectory, executable);
            using (var process = Process.Start(new ProcessStartInfo(path, arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }))
            {
                var read = process.StandardOutput.ReadToEndAsync();
                if (!process.WaitForExit(8000)) { process.Kill(); throw new TimeoutException(Path.GetFileName(path) + " timed out."); }
                if (process.ExitCode != 0) throw new InvalidOperationException(Path.GetFileName(path) + " failed.");
                return read.GetAwaiter().GetResult();
            }
        }
    }

    public sealed class RoutingEngine : IDisposable
    {
        private readonly string appDataDirectory;
        private readonly string settingsPath;
        private readonly string ownershipPath;
        private readonly object settingsLock = new object();
        private readonly IWindowsAudioAdapter audio;
        private readonly IMicrophoneSourceAdapter broadcast;
        private readonly ISessionDetector detector;
        private readonly Func<DateTime> utcNow;
        private readonly RoutingTransitionTracker defaultTransitions = new RoutingTransitionTracker();
        private readonly RoutingTransitionTracker appTransitions = new RoutingTransitionTracker();
        private readonly SourceSelectionRetry broadcastTransitions = new SourceSelectionRetry();

        private Timer timer;
        private int busy;
        private bool disposed;
        private RoutingSettings settings;
        private List<ApplicationRoute> owned = new List<ApplicationRoute>();
        private string lastStatus;
        private bool broadcastReady;
        private List<string> lastMicrophoneApps = new List<string>();
        private string configRecoveryWarning = "";

        public event Action<RoutingView> RoutingUpdated;
        public event Action<string> DiagnosticLogged;

        public string AppDataDirectory => appDataDirectory;
        public string ConfigRecoveryWarning => configRecoveryWarning;

        public RoutingEngine(
            string appDataDirectory,
            IWindowsAudioAdapter audioAdapter = null,
            IMicrophoneSourceAdapter broadcastAdapter = null,
            ISessionDetector sessionDetector = null,
            Func<DateTime> utcNowProvider = null)
        {
            this.appDataDirectory = string.IsNullOrWhiteSpace(appDataDirectory)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AudioSwitcher")
                : appDataDirectory;
            Directory.CreateDirectory(this.appDataDirectory);
            settingsPath = Path.Combine(this.appDataDirectory, "Routing.json");
            ownershipPath = Path.Combine(this.appDataDirectory, "ApplicationRouting.owned.json");

            audio = audioAdapter ?? new WindowsAudioAdapter();
            broadcast = broadcastAdapter ?? new BroadcastSourceAdapter();
            detector = sessionDetector ?? new WindowsSessionDetector();
            utcNow = utcNowProvider ?? (() => DateTime.UtcNow);

            var routingLoad = ConfigStore.LoadRoutingSettings(settingsPath);
            settings = routingLoad.Value;
            var ownedLoad = ConfigStore.LoadOwnedRoutes(ownershipPath);
            owned = ownedLoad.Value;

            var warnings = new[] { routingLoad.Warning, ownedLoad.Warning }.Where(w => !string.IsNullOrWhiteSpace(w)).ToArray();
            if (warnings.Length > 0) configRecoveryWarning = string.Join(" ", warnings);
        }

        public RoutingSettings GetSettingsSnapshot()
        {
            lock (settingsLock)
            {
                return JsonConvert.DeserializeObject<RoutingSettings>(JsonConvert.SerializeObject(settings));
            }
        }

        public List<ApplicationRoute> GetOwnedRoutesSnapshot()
        {
            lock (settingsLock)
            {
                return JsonConvert.DeserializeObject<List<ApplicationRoute>>(JsonConvert.SerializeObject(owned));
            }
        }

        public void SaveSettings(RoutingSettings next)
        {
            if (next == null) throw new ArgumentNullException(nameof(next));
            lock (settingsLock)
            {
                if (next.Rules == null) next.Rules = RoutingRule.Defaults();
                if (next.ApplicationRules == null) next.ApplicationRules = new List<ApplicationRoutingRule>();
                ConfigStore.SaveRoutingSettings(settingsPath, next);
                settings = JsonConvert.DeserializeObject<RoutingSettings>(JsonConvert.SerializeObject(next));
            }
        }

        public void SaveGeneralSettings(RoutingSettings next)
        {
            if (next == null) throw new ArgumentNullException(nameof(next));
            lock (settingsLock)
            {
                var merged = JsonConvert.DeserializeObject<RoutingSettings>(JsonConvert.SerializeObject(next));
                merged.ApplicationRules = settings.ApplicationRules ?? new List<ApplicationRoutingRule>();
                SaveSettings(merged);
            }
        }

        public void SaveApplicationRules(List<ApplicationRoutingRule> rules)
        {
            lock (settingsLock)
            {
                var next = JsonConvert.DeserializeObject<RoutingSettings>(JsonConvert.SerializeObject(settings));
                next.ApplicationRules = rules ?? new List<ApplicationRoutingRule>();
                SaveSettings(next);
            }
        }

        public bool ReleaseOwnedApplicationRoute(string application, string direction)
        {
            lock (settingsLock)
            {
                var existing = owned.FirstOrDefault(r =>
                    string.Equals(r.Application, application, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(r.Direction, direction, StringComparison.OrdinalIgnoreCase));
                if (existing == null) return false;
                if (!detector.IsProcessRunning(existing.Application)) return false;
                if (!audio.SetApplication(existing.Application, existing.Direction, null)) return false;
                owned.Remove(existing);
                SaveOwnership();
                appTransitions.Forget(existing.Key);
                return true;
            }
        }

        public void Start(int dueTimeMs = 1000, int periodMs = 5000)
        {
            if (disposed) throw new ObjectDisposedException(nameof(RoutingEngine));
            timer?.Dispose();
            timer = new Timer(_ => Tick(), null, dueTimeMs, periodMs);
        }

        public void Stop()
        {
            timer?.Change(Timeout.Infinite, Timeout.Infinite);
        }

        // Read-only enumeration for display when background routing is disabled.
        public List<AudioDeviceInfo> ReadDeviceSnapshot()
        {
            var allDevices = audio.ReadDevices().Where(row => Value(row, "Type") == "Device").ToList();
            return BuildDeviceSnapshot(allDevices);
        }
        public RoutingView EvaluateOnce()
        {
            RoutingSettings current;
            lock (settingsLock) current = JsonConvert.DeserializeObject<RoutingSettings>(JsonConvert.SerializeObject(settings));
            var view = Apply(current);
            Report(view);
            return view;
        }

        public void TriggerCheckNow()
        {
            ThreadPool.QueueUserWorkItem(_ => Tick());
        }

        private void Tick()
        {
            if (disposed || Interlocked.Exchange(ref busy, 1) != 0) return;
            try
            {
                RoutingSettings current;
                lock (settingsLock) current = JsonConvert.DeserializeObject<RoutingSettings>(JsonConvert.SerializeObject(settings));
                Report(Apply(current));
            }
            catch (Exception error)
            {
                Report(new RoutingView
                {
                    Summary = "Routing needs attention",
                    Devices = error.Message,
                    RouteFailedOrUnavailable = true,
                    RouteFailureReason = error.Message,
                    ConfigRecoveryWarning = configRecoveryWarning,
                    CheckedAt = DateTime.Now
                });
            }
            finally
            {
                Interlocked.Exchange(ref busy, 0);
            }
        }

        private void Report(RoutingView view)
        {
            var message = view.Summary + " " + view.Devices + " Apps: " + string.Join("; ", view.ApplicationResults) + " " + view.ApplicationNotice;
            if (message != lastStatus)
            {
                var line = DateTime.Now.ToString("s") + " " + message.Replace(Environment.NewLine, " | ");
                try
                {
                    File.AppendAllText(Path.Combine(appDataDirectory, "Routing.log"), line + Environment.NewLine);
                }
                catch { }
                lastStatus = message;
                DiagnosticLogged?.Invoke(line);
            }
            RoutingUpdated?.Invoke(view);
        }

        private RoutingView Apply(RoutingSettings current)
        {
            var rows = audio.ReadDevices();
            var allDevices = rows.Where(row => Value(row, "Type") == "Device").ToList();
            var activeDevices = allDevices.Where(row => Value(row, "Device State") == "Active").ToList();
            var vd = detector.IsVirtualDesktopConnected();
            var steam = detector.IsSteamStreaming();
            var nowLocal = DateTime.Now;

            var view = new RoutingView
            {
                AutomaticRoutingEnabled = current.Enabled,
                BroadcastEnabled = current.UseBroadcast,
                VirtualDesktopConnected = vd,
                SteamStreaming = steam,
                CheckedAt = nowLocal,
                ConfigRecoveryWarning = configRecoveryWarning,
                PlaybackDevices = allDevices.Where(row => Value(row, "Direction") == "Render").Select(DeviceLabel).Distinct().ToList(),
                MicrophoneDevices = allDevices.Where(row => Value(row, "Direction") == "Capture").Select(DeviceLabel).Distinct().ToList(),
                Detection = "VD session " + (vd ? "connected" : "disconnected") + " · Steam stream " + (steam ? "active" : "inactive") + " · Checked " + nowLocal.ToString("HH:mm:ss"),
                DevicesSnapshot = BuildDeviceSnapshot(allDevices)
            };

            PopulateActualDefaults(view, allDevices);

            if (current.Enabled)
            {
                try { ApplyApplications(current.ApplicationRules, activeDevices, vd, steam, view); }
                catch (Exception error)
                {
                    view.ApplicationResults = current.ApplicationRules.Select(r => "App routing: " + error.Message).ToList();
                    view.ApplicationNotice = error.Message;
                }
            }
            else
            {
                appTransitions.Clear();
                view.ApplicationResults = current.ApplicationRules.Select(r => "Automatic routing paused").ToList();
            }

            view.OwnedApplicationRoutes = GetOwnedRoutesSnapshot();

            var microphoneApps = new List<string>();
            if (current.Rules.Any(r => r.Enabled && r.Condition == "Application microphone active"))
            {
                try { lastMicrophoneApps = audio.ActiveMicrophoneApplications(); }
                catch (Exception error) { view.Detection += " · Microphone activity check unavailable: " + error.Message; }
                microphoneApps = lastMicrophoneApps;
                view.ActiveMicrophoneApps = new List<string>(microphoneApps);
                view.Detection += " · Active microphone apps: " + string.Join(", ", microphoneApps);
            }

            var chosen = ChooseRuleWithActivity(current.Rules, activeDevices, vd, microphoneApps, view.RuleResults);
            if (!current.Enabled || ShouldYieldToSteam(current.PauseForSteam, steam))
            {
                defaultTransitions.Clear();
                broadcastTransitions.Clear();
                view.YieldingToSteam = current.Enabled && ShouldYieldToSteam(current.PauseForSteam, steam);
                view.Summary = !current.Enabled ? "Automatic routing paused" : "Steam Remote Play controls audio";
                view.SelectedRuleReason = view.YieldingToSteam
                    ? "Yielding routing control during detected Steam Remote Play stream"
                    : "Automatic routing is turned off";
                view.Devices = DescribeDefaults(allDevices) + (string.IsNullOrEmpty(view.ApplicationNotice) ? "" : Environment.NewLine + "App routing: " + view.ApplicationNotice);
                view.RuleResults = current.Rules.Select(item => "Paused").ToList();
                return view;
            }

            if (chosen < 0)
            {
                defaultTransitions.Clear();
                broadcastTransitions.Clear();
                view.Summary = "Waiting for a matching rule";
                view.SelectedRuleReason = "No enabled rule currently has both its condition met and devices available";
                view.RouteFailedOrUnavailable = current.Rules.Any(r => r.Enabled);
                view.RouteFailureReason = view.RouteFailedOrUnavailable ? "No matching rule has available playback and microphone endpoints" : "";
                view.Devices = DescribeDefaults(allDevices) + (string.IsNullOrEmpty(view.ApplicationNotice) ? "" : Environment.NewLine + "App routing: " + view.ApplicationNotice);
                return view;
            }

            var rule = current.Rules[chosen];
            var output = FindDevice(activeDevices, "Render", rule.Playback);
            var source = FindDevice(activeDevices, "Capture", rule.Microphone);
            var mic = source;
            var processing = "Direct microphone";

            view.SelectedRuleIndex = chosen;
            view.SelectedRuleName = rule.Name ?? ("Rule " + (chosen + 1));
            view.SelectedRuleReason = DescribeRuleCondition(rule);
            view.DesiredPlayback = DeviceLabel(output);
            view.DesiredMicrophone = DeviceLabel(source);

            if (current.UseBroadcast && Value(source, "Device Name").IndexOf("NVIDIA Broadcast", StringComparison.OrdinalIgnoreCase) < 0)
            {
                var processed = Device(activeDevices, "Capture", "NVIDIA Broadcast");
                var syncSignature = Value(source, "Item ID") + "|" + Value(processed ?? new Dictionary<string, string>(), "Item ID") + "|" + detector.GetProcessIdentity("NVIDIA Broadcast UI.exe");
                var sourceLabel = DeviceLabel(source);
                view.BroadcastSourceDesired = sourceLabel;

                broadcastReady = processed != null && broadcast.IsSourceSelected(sourceLabel);
                if (!broadcastReady && processed != null && broadcastTransitions.NeedsAttempt(syncSignature, utcNow()))
                {
                    broadcastReady = broadcast.TrySelectSource(sourceLabel) && broadcast.IsSourceSelected(sourceLabel);
                    broadcastTransitions.Record(syncSignature, utcNow(), broadcastReady);
                }

                if (processed != null && broadcastReady)
                {
                    mic = processed;
                    view.DesiredMicrophone = DeviceLabel(processed);
                    view.BroadcastSynchronized = true;
                    view.BroadcastSourceActual = sourceLabel;
                    processing = "Mic source " + sourceLabel + " → NVIDIA Broadcast";
                }
                else
                {
                    view.BroadcastSynchronized = false;
                    if (broadcast is BroadcastSourceAdapter bsa)
                    {
                        string _;
                        view.BroadcastSourceActual = bsa.ReadCurrentSource(out _) ?? "";
                    }
                    processing = "Broadcast source not synchronized: " + (processed == null ? "processed microphone endpoint unavailable" : broadcast.LastError ?? "retry pending") + "; using direct microphone";
                }
            }
            else
            {
                broadcastTransitions.Clear();
                view.BroadcastSynchronized = false;
            }
            view.BroadcastStatus = processing;

            var changed = false;
            var defaultSignature = Value(output, "Item ID") + "|" + Value(mic, "Item ID") + "|" + DeviceTopology(activeDevices) + "|" + JsonConvert.SerializeObject(rule) + "|" + chosen + "|" + current.UseBroadcast + "|" + current.KeepDefaultsOnRule;
            var defaultsMatch = DefaultRolesMatch(output) && DefaultRolesMatch(mic);
            var applyDefaults = ShouldApplyDefaults(defaultTransitions.NeedsApply("defaults", defaultSignature, false), current.KeepDefaultsOnRule, defaultsMatch);
            if (applyDefaults)
            {
                changed = SetDefault(output);
                changed |= SetDefault(mic);
                defaultTransitions.Applied("defaults", defaultSignature);
            }

            if (changed)
            {
                allDevices = audio.ReadDevices().Where(row => Value(row, "Type") == "Device").ToList();
                view.DevicesSnapshot = BuildDeviceSnapshot(allDevices);
                PopulateActualDefaults(view, allDevices);
            }

            view.RuleResults[chosen] = current.KeepDefaultsOnRule
                ? (changed ? "Restored matched rule" : "Defaults match rule")
                : (applyDefaults ? "Applied on change" : (defaultsMatch ? "Windows manages defaults" : "Other default retained; keep-rule mode is off"));
            view.Summary = "Selected rule " + (chosen + 1) + " — " + rule.Name;
            view.Devices = DescribeDefaults(allDevices) + Environment.NewLine + processing + (string.IsNullOrEmpty(view.ApplicationNotice) ? "" : Environment.NewLine + "App routing: " + view.ApplicationNotice);
            return view;
        }

        private static string DescribeRuleCondition(RoutingRule rule)
        {
            if (rule.Condition == "VD connected") return "Virtual Desktop stream detected";
            if (rule.Condition == "Application microphone active") return "Active microphone capture by " + (rule.ActivityApplication ?? "configured app");
            return "Standard / devices available";
        }

        private static List<AudioDeviceInfo> BuildDeviceSnapshot(List<Dictionary<string, string>> allDevices)
        {
            return allDevices.Select(row =>
            {
                var direction = Value(row, "Direction");
                var name = Value(row, "Name");
                var adapter = Value(row, "Device Name");
                var capture = direction == "Capture";
                return new AudioDeviceInfo
                {
                    Id = Value(row, "Item ID"),
                    Name = name,
                    AdapterName = adapter,
                    Label = DeviceLabel(row),
                    Direction = direction,
                    State = Value(row, "Device State"),
                    IsDefault = Value(row, "Default") == direction,
                    IsDefaultMultimedia = Value(row, "Default Multimedia") == direction,
                    IsDefaultCommunications = Value(row, "Default Communications") == direction,
                    IconKind = DeviceIconClassifier.Classify(name, adapter, "", capture)
                };
            }).ToList();
        }

        private static void PopulateActualDefaults(RoutingView view, List<Dictionary<string, string>> allDevices)
        {
            var output = allDevices.FirstOrDefault(row => Value(row, "Default") == "Render");
            var input = allDevices.FirstOrDefault(row => Value(row, "Default") == "Capture");
            var outputComm = allDevices.FirstOrDefault(row => Value(row, "Default Communications") == "Render");
            var inputComm = allDevices.FirstOrDefault(row => Value(row, "Default Communications") == "Capture");
            view.ActualPlayback = output == null ? "Unavailable" : DeviceLabel(output);
            view.ActualMicrophone = input == null ? "Unavailable" : DeviceLabel(input);
            view.ActualPlaybackCommunications = outputComm == null ? "Unavailable" : DeviceLabel(outputComm);
            view.ActualMicrophoneCommunications = inputComm == null ? "Unavailable" : DeviceLabel(inputComm);
        }

        private void SaveOwnership()
        {
            ConfigStore.SaveOwnedRoutes(ownershipPath, owned);
        }

        private static string DeviceTopology(IEnumerable<Dictionary<string, string>> devices)
        { return string.Join(";", devices.Select(d => Value(d, "Item ID")).OrderBy(id => id, StringComparer.Ordinal)); }

        private void ApplyApplications(List<ApplicationRoutingRule> rules, List<Dictionary<string, string>> devices, bool vd, bool steam, RoutingView view)
        {
            var desired = ApplicationRouting.Plan(rules, devices, vd, steam, view.ApplicationResults);
            appTransitions.Retain(desired.Select(r => r.Key));
            foreach (var previous in owned.ToList())
            {
                if (!ApplicationRouting.ValidApplication(previous.Application) || (previous.Direction != "Capture" && previous.Direction != "Render"))
                    throw new InvalidOperationException("Invalid application ownership record.");
                if (!ApplicationRouting.ShouldRelease(previous, desired, rules, steam)) continue;
                if (!detector.IsProcessRunning(previous.Application)) continue; // retain ownership until a restart permits cleanup
                if (!audio.SetApplication(previous.Application, previous.Direction, null)) continue;
                owned.Remove(previous);
                SaveOwnership();
                appTransitions.Forget(previous.Key);
            }

            foreach (var route in desired)
            {
                var processIdentity = detector.GetProcessIdentity(route.Application);
                if (string.IsNullOrEmpty(processIdentity))
                {
                    appTransitions.Forget(route.Key);
                    for (int i = 0; i < rules.Count; i++)
                        if (view.ApplicationResults[i].StartsWith("Preference requested") &&
                            string.Equals(rules[i].Application, route.Application, StringComparison.OrdinalIgnoreCase) &&
                            rules[i].Direction == route.Direction)
                            view.ApplicationResults[i] = "Waiting for application";
                    continue;
                }
                if (!owned.Any(r => r.Key == route.Key)) { owned.Add(route); SaveOwnership(); }
                var signature = route.Target + "|" + route.PolicyToken + "|" + processIdentity + "|" + DeviceTopology(devices);
                var apply = appTransitions.NeedsApply(route.Key, signature, route.EnforceRepeatedly);
                if (apply)
                {
                    if (!audio.SetApplication(route.Application, route.Direction, route.Target))
                    {
                        appTransitions.Forget(route.Key);
                        for (int i = 0; i < rules.Count; i++)
                            if (view.ApplicationResults[i].StartsWith("Preference requested") &&
                                string.Equals(rules[i].Application, route.Application, StringComparison.OrdinalIgnoreCase) &&
                                rules[i].Direction == route.Direction)
                                view.ApplicationResults[i] = "Waiting for application audio session";
                        continue;
                    }
                    appTransitions.Applied(route.Key, signature);
                }
                for (int i = 0; i < rules.Count; i++)
                    if (view.ApplicationResults[i].StartsWith("Preference requested") &&
                        string.Equals(rules[i].Application, route.Application, StringComparison.OrdinalIgnoreCase) &&
                        rules[i].Direction == route.Direction)
                        view.ApplicationResults[i] = route.EnforceRepeatedly
                            ? "Repeated enforcement enabled"
                            : (apply ? "Preference requested on change" : "Windows manages saved preference");
            }
        }

        public static bool ShouldYieldToSteam(bool enabled, bool streaming)
        { return enabled && streaming; }

        public static int ChooseRule(List<RoutingRule> rules, List<Dictionary<string, string>> activeDevices, bool vd, List<string> results)
        { return ChooseRuleWithActivity(rules, activeDevices, vd, new List<string>(), results); }

        public static int ChooseRuleWithActivity(List<RoutingRule> rules, List<Dictionary<string, string>> activeDevices, bool vd, List<string> microphoneApps, List<string> results)
        {
            var selected = -1;
            foreach (var rule in rules ?? new List<RoutingRule>())
            {
                string result;
                if (!rule.Enabled) result = "Disabled";
                else if (rule.Condition == "Application microphone active" && !ApplicationRouting.ValidApplication(rule.ActivityApplication)) result = "Choose an application .exe";
                else if (rule.Condition == "Application microphone active" && !microphoneApps.Contains(rule.ActivityApplication, StringComparer.OrdinalIgnoreCase)) result = "Application microphone inactive";
                else if (rule.Condition == "VD connected" && !vd) result = "VD disconnected";
                else if (FindDevice(activeDevices, "Render", rule.Playback) == null) result = "Playback unavailable";
                else if (FindDevice(activeDevices, "Capture", rule.Microphone) == null) result = "Mic unavailable";
                else if (selected >= 0) result = "Ready, lower priority";
                else { selected = results.Count; result = "In use"; }
                results.Add(result);
            }
            return selected;
        }

        public static string DeviceLabel(Dictionary<string, string> row)
        { return Value(row, "Name") + " (" + Regex.Replace(Value(row, "Device Name"), @"^\d+\s*-\s*", "") + ")"; }

        private static Dictionary<string, string> FindDevice(IEnumerable<Dictionary<string, string>> devices, string direction, string label)
        { return devices.FirstOrDefault(row => Value(row, "Direction") == direction && DeviceLabel(row).Equals(label, StringComparison.OrdinalIgnoreCase)); }

        private static string DescribeDefaults(IEnumerable<Dictionary<string, string>> devices)
        {
            var output = devices.FirstOrDefault(row => Value(row, "Default") == "Render");
            var input = devices.FirstOrDefault(row => Value(row, "Default") == "Capture");
            return "Windows output  " + (output == null ? "Unavailable" : DeviceLabel(output)) + Environment.NewLine +
                   "Windows input  " + (input == null ? "Unavailable" : DeviceLabel(input));
        }

        public static bool ShouldApplyDefaults(bool transition, bool keepOnRule, bool matches)
        { return transition || (keepOnRule && !matches); }

        public static bool DefaultRolesMatch(Dictionary<string, string> endpoint)
        {
            var direction = Value(endpoint, "Direction");
            return (direction == "Capture" || direction == "Render") &&
                   Value(endpoint, "Default") == direction &&
                   Value(endpoint, "Default Multimedia") == direction &&
                   Value(endpoint, "Default Communications") == direction;
        }

        private bool SetDefault(Dictionary<string, string> endpoint)
        {
            if (!DefaultRolesMatch(endpoint))
            {
                audio.SetDefault(Value(endpoint, "Item ID"));
                return true;
            }
            return false;
        }

        public static string Value(Dictionary<string, string> row, string key)
        { string value; return row != null && row.TryGetValue(key, out value) ? value ?? "" : ""; }

        private static Dictionary<string, string> Device(IEnumerable<Dictionary<string, string>> devices, string direction, string name)
        { return devices.FirstOrDefault(row => Value(row, "Direction") == direction && Value(row, "Device Name").IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0); }

        public static bool HasVirtualDesktopStream(string connections, string[] ids)
        {
            return (connections ?? "").Split('\n').Any(line =>
            {
                var fields = Regex.Split(line.Trim(), @"\s+");
                return fields.Length == 5 && fields[3] == "ESTABLISHED" && ids.Contains(fields[4]) && Regex.IsMatch(fields[1], @":388[234]0$");
            });
        }

        public static bool HasSteamStream(string text, DateTime steamStarted)
        {
            var events = Regex.Matches(text ?? "", @"(?m)^\[(?<time>[^\]]+)\].*>>> (?<event>Starting|Stopped) (desktop|VR) stream");
            if (events.Count == 0) return false;
            var last = events[events.Count - 1];
            DateTime timestamp;
            return last.Groups["event"].Value == "Starting" &&
                   DateTime.TryParseExact(last.Groups["time"].Value, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out timestamp) &&
                   timestamp >= steamStarted.AddSeconds(-1);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            timer?.Dispose();
            timer = null;
        }
    }
}
