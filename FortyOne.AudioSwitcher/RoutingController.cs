using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace FortyOne.AudioSwitcher
{
    internal sealed class RoutingSettings
    {
        public bool Enabled = false;
        public bool PauseForSteam = true;
        public bool UseBroadcast = false;
        public bool KeepDefaultsOnRule = false;
        public List<RoutingRule> Rules = RoutingRule.Defaults();
        public List<ApplicationRoutingRule> ApplicationRules = new List<ApplicationRoutingRule>();
    }

    internal sealed class RoutingController
    {
        private readonly string directory = AppDomain.CurrentDomain.BaseDirectory;
        private readonly string settingsPath = Path.Combine(Program.AppDataDirectory, "Routing.json");
        private readonly JavaScriptSerializer json = new JavaScriptSerializer();
        private readonly RoutingPanel panel;
        private readonly ApplicationRoutingPanel applicationPanel;
        private readonly string ownershipPath = Path.Combine(Program.AppDataDirectory, "ApplicationRouting.owned.json");
        private List<ApplicationRoute> owned = new List<ApplicationRoute>();
        private readonly TabPage page;
        private readonly TabPage applicationPage;
        private readonly object settingsLock = new object();
        private readonly System.Threading.Timer timer;
        private RoutingSettings settings;
        private int busy;
        private readonly IWindowsAudioAdapter audio = new WindowsAudioAdapter();
        private readonly IMicrophoneSourceAdapter broadcast = new BroadcastSourceAdapter();
        private string lastStatus;
        private readonly RoutingTransitionTracker defaultTransitions = new RoutingTransitionTracker();
        private readonly RoutingTransitionTracker appTransitions = new RoutingTransitionTracker();
        private readonly SourceSelectionRetry broadcastTransitions = new SourceSelectionRetry();
        private bool broadcastReady;
        private List<string> lastMicrophoneApps = new List<string>();

        public RoutingController(TabControl tabs)
        {
            settings = File.Exists(settingsPath)
                ? json.Deserialize<RoutingSettings>(File.ReadAllText(settingsPath)) : new RoutingSettings();
            if (settings.Rules == null || settings.Rules.Count == 0) settings.Rules = RoutingRule.Defaults();
            if (settings.ApplicationRules == null) settings.ApplicationRules = new List<ApplicationRoutingRule>();
            if (File.Exists(ownershipPath)) owned = json.Deserialize<List<ApplicationRoute>>(File.ReadAllText(ownershipPath));
            SaveSettings(settings);
            page = new TabPage("General routing") { AutoScroll = true };
            panel = new RoutingPanel(settings, next => {
                lock (settingsLock) { next.ApplicationRules = settings.ApplicationRules; SaveSettings(next); }
            });
            applicationPage = new TabPage("Application routing");
            applicationPanel = new ApplicationRoutingPanel(settings.ApplicationRules, rules => {
                lock (settingsLock) {
                    var next = json.Deserialize<RoutingSettings>(json.Serialize(settings));
                    next.ApplicationRules = rules; SaveSettings(next);
                }
            });
            applicationPage.Controls.Add(applicationPanel);
            var tabHandle = tabs.Handle; // TabPages.Insert needs the native tab to exist, including tray startup.
            tabs.TabPages.Add(applicationPage);
            page.Controls.Add(panel);
            tabs.TabPages.Insert(0, page);
            DeviceArtwork.Navigation(tabs);
            tabs.SelectedTab = page;
            timer = new System.Threading.Timer(state => Tick(), null, 1000, 5000);
            tabs.Disposed += (sender, args) => timer.Dispose();
        }

        public void ShowEditor(TabControl tabs)
        {
            // Reinsert both dynamic pages after any window-handle recreation.
            tabs.SuspendLayout();
            try {
                tabs.TabPages.Remove(page); tabs.TabPages.Remove(applicationPage);
                tabs.TabPages.Insert(0, page); tabs.TabPages.Insert(1, applicationPage);
                tabs.SelectedTab = page;
            } finally { tabs.ResumeLayout(true); }
        }

        private void SaveSettings(RoutingSettings next)
        {
            lock (settingsLock)
            {
                var temporary = settingsPath + ".tmp";
                File.WriteAllText(temporary, new JavaScriptSerializer().Serialize(next));
                if (File.Exists(settingsPath)) File.Replace(temporary, settingsPath, settingsPath + ".bak");
                else File.Move(temporary, settingsPath);
                settings = next;
            }
        }

        private void Tick()
        {
            if (Interlocked.Exchange(ref busy, 1) != 0) return;
            try
            {
                RoutingSettings current;
                lock (settingsLock) current = settings;
                Report(Apply(current));
            }
            catch (Exception error) { Report(new RoutingView { Summary = "Routing needs attention", Devices = error.Message }); }
            finally { Interlocked.Exchange(ref busy, 0); }
        }

        private void Report(RoutingView view)
        {
            var message = view.Summary + " " + view.Devices + " Apps: " + string.Join("; ", view.ApplicationResults) + " " + view.ApplicationNotice;
            if (message != lastStatus)
            {
                File.AppendAllText(Path.Combine(Program.AppDataDirectory, "Routing.log"), DateTime.Now.ToString("s") + " " + message.Replace(Environment.NewLine, " | ") + Environment.NewLine);
                lastStatus = message;
            }
            panel.UpdateRouting(view);
            applicationPanel.UpdateRouting(view);
        }

        private List<Dictionary<string, string>> ReadAudio()
        { return audio.ReadDevices(); }

        private RoutingView Apply(RoutingSettings current)
        {
            var rows = ReadAudio();
            var allDevices = rows.Where(row => Value(row, "Type") == "Device").ToList();
            var activeDevices = allDevices.Where(row => Value(row, "Device State") == "Active").ToList();
            var vd = VirtualDesktopConnected();
            var steam = SteamStreaming();
            var view = new RoutingView {
                PlaybackDevices = allDevices.Where(row => Value(row, "Direction") == "Render").Select(DeviceLabel).Distinct().ToList(),
                MicrophoneDevices = allDevices.Where(row => Value(row, "Direction") == "Capture").Select(DeviceLabel).Distinct().ToList(),
                Detection = "VD session " + (vd ? "connected" : "disconnected") + " · Steam stream " + (steam ? "active" : "inactive") + " · Checked " + DateTime.Now.ToString("HH:mm:ss")
            };
            if (current.Enabled) {
                try { ApplyApplications(current.ApplicationRules, activeDevices, vd, steam, view); }
                catch (Exception error) { view.ApplicationResults = current.ApplicationRules.Select(r => "App routing: " + error.Message).ToList(); view.ApplicationNotice = error.Message; }
            }
            else { appTransitions.Clear(); view.ApplicationResults = current.ApplicationRules.Select(r => "Automatic routing paused").ToList(); }
            var microphoneApps = new List<string>();
            if (current.Rules.Any(r => r.Enabled && r.Condition == "Application microphone active")) {
                try { lastMicrophoneApps = audio.ActiveMicrophoneApplications(); }
                catch (Exception error) { view.Detection += " · Microphone activity check unavailable: " + error.Message; }
                microphoneApps = lastMicrophoneApps;
                view.Detection += " · Active microphone apps: " + string.Join(", ", microphoneApps);
            }
            var chosen = ChooseRuleWithActivity(current.Rules, activeDevices, vd, microphoneApps, view.RuleResults);
            if (!current.Enabled || ShouldYieldToSteam(current.PauseForSteam, steam))
            {
                defaultTransitions.Clear(); broadcastTransitions.Clear();
                view.Summary = !current.Enabled ? "Automatic routing paused" : "Steam Remote Play controls audio";
                view.Devices = DescribeDefaults(allDevices) + (string.IsNullOrEmpty(view.ApplicationNotice) ? "" : Environment.NewLine + "App routing: " + view.ApplicationNotice);
                view.RuleResults = current.Rules.Select(item => "Paused").ToList();
                return view;
            }
            if (chosen < 0)
            {
                defaultTransitions.Clear(); broadcastTransitions.Clear();
                view.Summary = "Waiting for a matching rule";
                view.Devices = DescribeDefaults(allDevices) + (string.IsNullOrEmpty(view.ApplicationNotice) ? "" : Environment.NewLine + "App routing: " + view.ApplicationNotice);
                return view;
            }
            var rule = current.Rules[chosen];
            var output = FindDevice(activeDevices, "Render", rule.Playback);
            var source = FindDevice(activeDevices, "Capture", rule.Microphone);
            var mic = source;
            var processing = "Direct microphone";
            if (current.UseBroadcast && Value(source, "Device Name").IndexOf("NVIDIA Broadcast", StringComparison.OrdinalIgnoreCase) < 0)
            {
                var processed = Device(activeDevices, "Capture", "NVIDIA Broadcast");
                var syncSignature = Value(source, "Item ID") + "|" + Value(processed ?? new Dictionary<string,string>(), "Item ID") + "|" + ProcessIdentity("NVIDIA Broadcast UI.exe");
                var sourceLabel=DeviceLabel(source);
                broadcastReady=processed!=null && broadcast.IsSourceSelected(sourceLabel);
                if(!broadcastReady && processed!=null && broadcastTransitions.NeedsAttempt(syncSignature,DateTime.UtcNow)) {
                    broadcastReady=broadcast.TrySelectSource(sourceLabel) && broadcast.IsSourceSelected(sourceLabel);
                    broadcastTransitions.Record(syncSignature,DateTime.UtcNow,broadcastReady);
                }
                if (processed != null && broadcastReady)
                {
                    mic = processed;
                    processing = "Mic source " + DeviceLabel(source) + " → NVIDIA Broadcast";
                }
                else processing = "Broadcast source not synchronized: " + (processed==null ? "processed microphone endpoint unavailable" : broadcast.LastError ?? "retry pending") + "; using direct microphone";
            }
            else broadcastTransitions.Clear();
            var changed = false;
            var defaultSignature = Value(output, "Item ID") + "|" + Value(mic, "Item ID") + "|" + DeviceTopology(activeDevices) + "|" + json.Serialize(rule) + "|" + chosen + "|" + current.UseBroadcast + "|" + current.KeepDefaultsOnRule;
            var defaultsMatch = DefaultRolesMatch(output) && DefaultRolesMatch(mic);
            var applyDefaults = ShouldApplyDefaults(defaultTransitions.NeedsApply("defaults", defaultSignature, false), current.KeepDefaultsOnRule, defaultsMatch);
            if (applyDefaults) {
                changed = SetDefault(output);
                changed |= SetDefault(mic);
                defaultTransitions.Applied("defaults", defaultSignature);
            }
            if (changed) allDevices = ReadAudio().Where(row => Value(row, "Type") == "Device").ToList();
            view.RuleResults[chosen] = current.KeepDefaultsOnRule
                ? (changed ? "Restored matched rule" : "Defaults match rule")
                : (applyDefaults ? "Applied on change" : (defaultsMatch ? "Windows manages defaults" : "Other default retained; keep-rule mode is off"));
            view.Summary = "Selected rule " + (chosen + 1) + " — " + rule.Name;
            view.Devices = DescribeDefaults(allDevices) + Environment.NewLine + processing + (string.IsNullOrEmpty(view.ApplicationNotice) ? "" : Environment.NewLine + "App routing: " + view.ApplicationNotice);
            return view;
        }

        private void SaveOwnership()
        {
            var temporary = ownershipPath + ".tmp";
            File.WriteAllText(temporary, json.Serialize(owned));
            if (File.Exists(ownershipPath)) File.Replace(temporary, ownershipPath, ownershipPath + ".bak");
            else File.Move(temporary, ownershipPath);
        }

        private static string DeviceTopology(IEnumerable<Dictionary<string, string>> devices)
        { return string.Join(";", devices.Select(d => Value(d, "Item ID")).OrderBy(id => id, StringComparer.Ordinal)); }

        private static string ProcessIdentity(string application)
        {
            var processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(application));
            var identities = new List<string>();
            foreach (var process in processes) {
                try { identities.Add(process.Id + ":" + process.StartTime.ToUniversalTime().Ticks); }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { identities.Add(process.Id.ToString()); }
                finally { process.Dispose(); }
            }
            return string.Join(";", identities.OrderBy(id => id, StringComparer.Ordinal));
        }

        private static bool Running(string application)
        {
            var processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(application));
            var running = processes.Length != 0;
            foreach (var process in processes) process.Dispose();
            return running;
        }

        private void ApplyApplications(List<ApplicationRoutingRule> rules, List<Dictionary<string, string>> devices, bool vd, bool steam, RoutingView view)
        {
            var desired = ApplicationRouting.Plan(rules, devices, vd, steam, view.ApplicationResults);
            appTransitions.Retain(desired.Select(r => r.Key));
            foreach (var previous in owned.ToList())
            {
                if (!ApplicationRouting.ValidApplication(previous.Application) || (previous.Direction != "Capture" && previous.Direction != "Render"))
                    throw new InvalidOperationException("Invalid application ownership record.");
                if (!ApplicationRouting.ShouldRelease(previous, desired, rules, steam)) continue;
                if (!Running(previous.Application)) continue; // retain ownership until a restart permits cleanup
                if (!audio.SetApplication(previous.Application, previous.Direction, null)) continue;
                owned.Remove(previous); SaveOwnership(); appTransitions.Forget(previous.Key);
            }
            foreach (var route in desired)
            {
                var processIdentity = ProcessIdentity(route.Application);
                if (string.IsNullOrEmpty(processIdentity))
                {
                    appTransitions.Forget(route.Key);
                    for (int i = 0; i < rules.Count; i++)
                        if (view.ApplicationResults[i].StartsWith("Preference requested") && string.Equals(rules[i].Application, route.Application, StringComparison.OrdinalIgnoreCase) && rules[i].Direction == route.Direction)
                            view.ApplicationResults[i] = "Waiting for application";
                    continue;
                }
                if (!owned.Any(r => r.Key == route.Key)) { owned.Add(route); SaveOwnership(); }
                var signature = route.Target + "|" + route.PolicyToken + "|" + processIdentity + "|" + DeviceTopology(devices);
                var apply = appTransitions.NeedsApply(route.Key, signature, route.EnforceRepeatedly);
                if (apply) {
                    if (!audio.SetApplication(route.Application, route.Direction, route.Target)) {
                        appTransitions.Forget(route.Key);
                        for (int i = 0; i < rules.Count; i++)
                            if (view.ApplicationResults[i].StartsWith("Preference requested") && string.Equals(rules[i].Application, route.Application, StringComparison.OrdinalIgnoreCase) && rules[i].Direction == route.Direction)
                                view.ApplicationResults[i] = "Waiting for application audio session";
                        continue;
                    }
                    appTransitions.Applied(route.Key, signature);
                }
                for (int i = 0; i < rules.Count; i++)
                    if (view.ApplicationResults[i].StartsWith("Preference requested") && string.Equals(rules[i].Application, route.Application, StringComparison.OrdinalIgnoreCase) && rules[i].Direction == route.Direction)
                        view.ApplicationResults[i] = route.EnforceRepeatedly ? "Repeated enforcement enabled" : (apply ? "Preference requested on change" : "Windows manages saved preference");
            }
        }

        internal static bool ShouldYieldToSteam(bool enabled, bool streaming)
        { return enabled && streaming; }

        internal static int ChooseRule(List<RoutingRule> rules, List<Dictionary<string, string>> activeDevices, bool vd, List<string> results)
        { return ChooseRuleWithActivity(rules, activeDevices, vd, new List<string>(), results); }

        internal static int ChooseRuleWithActivity(List<RoutingRule> rules, List<Dictionary<string, string>> activeDevices, bool vd, List<string> microphoneApps, List<string> results)
        {
            var selected = -1;
            foreach (var rule in rules)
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

        internal static string DeviceLabel(Dictionary<string, string> row)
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

        internal static bool ShouldApplyDefaults(bool transition, bool keepOnRule, bool matches)
        { return transition || (keepOnRule && !matches); }

        internal static bool DefaultRolesMatch(Dictionary<string, string> endpoint)
        {
            var direction = Value(endpoint, "Direction");
            return (direction == "Capture" || direction == "Render") && Value(endpoint, "Default") == direction &&
                Value(endpoint, "Default Multimedia") == direction && Value(endpoint, "Default Communications") == direction;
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

        internal static string Value(Dictionary<string, string> row, string key)
        { string value; return row.TryGetValue(key, out value) ? value ?? "" : ""; }

        private static Dictionary<string, string> Device(IEnumerable<Dictionary<string, string>> devices, string direction, string name)
        { return devices.FirstOrDefault(row => Value(row, "Direction") == direction && Value(row, "Device Name").IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0); }

        private bool VirtualDesktopConnected()
        {
            var ids = Process.GetProcessesByName("VirtualDesktop.Streamer").Select(process => process.Id.ToString()).ToArray();
            if (ids.Length == 0) return false;
            return HasVirtualDesktopStream(Run(Path.Combine(Environment.SystemDirectory, "netstat.exe"), "-ano -p TCP"), ids);
        }

        internal static bool HasVirtualDesktopStream(string connections, string[] ids)
        {
            return connections.Split('\n').Any(line => {
                var fields = Regex.Split(line.Trim(), @"\s+");
                return fields.Length == 5 && fields[3] == "ESTABLISHED" && ids.Contains(fields[4]) && Regex.IsMatch(fields[1], @":388[234]0$");
            });
        }

        private static bool SteamStreaming()
        {
            if (Process.GetProcessesByName("streaming_client").Any() || Process.GetProcessesByName("streaming_client64").Any()) return true;
            var steamPath = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            var steam = Process.GetProcessesByName("steam").FirstOrDefault();
            if (steamPath == null || steam == null) return false;
            var log = Path.Combine(steamPath, "logs", "streaming_log.txt");
            if (!File.Exists(log)) return false;
            using (var stream = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (stream.Length > 131072) stream.Seek(-131072, SeekOrigin.End);
                var text = new StreamReader(stream).ReadToEnd();
                return HasSteamStream(text, steam.StartTime);
            }
        }

        internal static bool HasSteamStream(string text, DateTime steamStarted)
        {
            var events = Regex.Matches(text, @"(?m)^\[(?<time>[^\]]+)\].*>>> (?<event>Starting|Stopped) (desktop|VR) stream");
            if (events.Count == 0) return false;
            var last = events[events.Count - 1];
            DateTime timestamp;
            return last.Groups["event"].Value == "Starting" &&
                DateTime.TryParseExact(last.Groups["time"].Value, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out timestamp) &&
                timestamp >= steamStarted.AddSeconds(-1);
        }

        private string Run(string executable, string arguments)
        {
            var path = Path.IsPathRooted(executable) ? executable : Path.Combine(directory, executable);
            using (var process = Process.Start(new ProcessStartInfo(path, arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }))
            {
                var read = process.StandardOutput.ReadToEndAsync();
                if (!process.WaitForExit(8000)) { process.Kill(); throw new TimeoutException(Path.GetFileName(path) + " timed out."); }
                if (process.ExitCode != 0) throw new InvalidOperationException(Path.GetFileName(path) + " failed.");
                return read.GetAwaiter().GetResult();
            }
        }
    }
}

