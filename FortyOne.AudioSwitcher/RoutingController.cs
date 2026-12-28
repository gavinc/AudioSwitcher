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
        public bool PauseForSteam = false;
        public bool UseBroadcast = false;
        public bool AmplifyBigscreen = false;
        public List<RoutingRule> Rules = RoutingRule.Defaults();
    }

    internal sealed class RoutingController
    {
        private readonly string directory = AppDomain.CurrentDomain.BaseDirectory;
        private readonly string settingsPath = Path.Combine(Program.AppDataDirectory, "Routing.json");
        private readonly JavaScriptSerializer json = new JavaScriptSerializer();
        private readonly RoutingPanel panel;
        private readonly TabPage page;
        private readonly object settingsLock = new object();
        private readonly System.Threading.Timer timer;
        private RoutingSettings settings;
        private int busy;
        private int mixerId;
        private bool amplified;
        private bool bigscreenWasRouted;
        private int normalBigscreenId;
        private string lastStatus;

        public RoutingController(TabControl tabs)
        {
            settings = File.Exists(settingsPath)
                ? json.Deserialize<RoutingSettings>(File.ReadAllText(settingsPath)) : new RoutingSettings();
            if (settings.Rules == null || settings.Rules.Count == 0) settings.Rules = RoutingRule.Defaults();
            SaveSettings(settings);
            page = new TabPage("Routing") { AutoScroll = true };
            panel = new RoutingPanel(settings, SaveSettings);
            page.Controls.Add(panel);
            tabs.TabPages.Insert(0, page);
            tabs.SelectedTab = page;
            timer = new System.Threading.Timer(state => Tick(), null, 1000, 5000);
            tabs.Disposed += (sender, args) => timer.Dispose();
        }

        public void ShowEditor(TabControl tabs)
        {
            tabs.TabPages.Remove(page);
            tabs.TabPages.Insert(0, page);
            tabs.SelectedTab = page;
            page.Show();
            panel.Show();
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
            var message = view.Summary + " " + view.Devices;
            if (message != lastStatus)
            {
                File.AppendAllText(Path.Combine(Program.AppDataDirectory, "Routing.log"), DateTime.Now.ToString("s") + " " + message.Replace(Environment.NewLine, " | ") + Environment.NewLine);
                lastStatus = message;
            }
            panel.UpdateRouting(view);
        }

        private List<Dictionary<string, string>> ReadAudio()
        {
            return json.Deserialize<List<Dictionary<string, string>>>(Run("SoundVolumeView.exe", "/sjson \"\" /Columns \"Name,Type,Direction,DeviceName,DeviceState,Default,DefaultMultimedia,DefaultCommunications,ItemID,ProcessID\""));
        }

        private RoutingView Apply(RoutingSettings current)
        {
            var rows = ReadAudio();
            var allDevices = rows.Where(row => Value(row, "Type") == "Device").ToList();
            var activeDevices = allDevices.Where(row => Value(row, "Device State") == "Active").ToList();
            var vd = VirtualDesktopConnected();
            var steam = SteamStreaming();
            var view = new RoutingView {
                PlaybackDevices = allDevices.Where(row => Value(row, "Direction") == "Render").Select(DeviceLabel).Distinct().ToList(),
                MicrophoneDevices = allDevices.Where(row => Value(row, "Direction") == "Capture" && !Value(row, "Device Name").Contains("NVIDIA Broadcast")).Select(DeviceLabel).Distinct().ToList(),
                Detection = "VD session " + (vd ? "connected" : "disconnected") + " · Steam stream " + (steam ? "active" : "inactive") + " · Checked " + DateTime.Now.ToString("HH:mm:ss")
            };
            var chosen = ChooseRule(current.Rules, activeDevices, vd, view.RuleResults);
            if (!current.Enabled || current.PauseForSteam || steam)
            {
                view.Summary = !current.Enabled ? "Automatic routing paused" : "Steam Remote Play controls audio";
                view.Devices = DescribeDefaults(allDevices);
                view.RuleResults = current.Rules.Select(item => "Paused").ToList();
                return view;
            }
            if (chosen < 0)
            {
                view.Summary = "Waiting for a matching rule";
                view.Devices = DescribeDefaults(allDevices);
                return view;
            }
            var rule = current.Rules[chosen];
            var output = FindDevice(activeDevices, "Render", rule.Playback);
            var source = FindDevice(activeDevices, "Capture", rule.Microphone);
            var mic = source;
            var processing = "Direct microphone";
            if (current.UseBroadcast)
            {
                var processed = Device(activeDevices, "Capture", "NVIDIA Broadcast");
                if (processed != null && BroadcastConnector.SelectMicrophone(DeviceLabel(source)))
                {
                    mic = processed;
                    processing = "Mic source " + DeviceLabel(source) + " → NVIDIA Broadcast";
                }
                else processing = "Broadcast unavailable for this source; using direct microphone";
            }
            var changed = SetDefault(output);
            changed |= SetDefault(mic);
            var bigscreen = current.AmplifyBigscreen && vd && rule.Condition == "VD connected";
            RouteBigscreen(activeDevices, rows, bigscreen);
            if (changed) allDevices = ReadAudio().Where(row => Value(row, "Type") == "Device").ToList();
            view.Summary = "Using rule " + (chosen + 1) + " — " + rule.Name;
            view.Devices = DescribeDefaults(allDevices) + Environment.NewLine + processing +
                (bigscreen && Process.GetProcessesByName("Bigscreen").Any() ? " · Bigscreen uses amplified B1" : "");
            return view;
        }

        internal static int ChooseRule(List<RoutingRule> rules, List<Dictionary<string, string>> activeDevices, bool vd, List<string> results)
        {
            var selected = -1;
            foreach (var rule in rules)
            {
                string result;
                if (!rule.Enabled) result = "Disabled";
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

        private void RouteBigscreen(List<Dictionary<string, string>> devices, List<Dictionary<string, string>> rows, bool vd)
        {
            var running = Process.GetProcessesByName("Bigscreen").FirstOrDefault();
            if (running == null) { amplified = false; return; }
            if (!vd)
            {
                if (bigscreenWasRouted || normalBigscreenId != running.Id)
                    Run("SoundVolumeView.exe", "/SetAppDefault DefaultCaptureDevice all Bigscreen.exe");
                normalBigscreenId = running.Id;
                bigscreenWasRouted = false;
                amplified = false;
                return;
            }
            normalBigscreenId = 0;
            var bus = devices.SingleOrDefault(row => Value(row, "Direction") == "Capture" && Value(row, "Name") == "Voicemeeter Out B1");
            if (bus == null) throw new InvalidOperationException("Voicemeeter B1 is unavailable.");
            var mixer = Process.GetProcessesByName("voicemeeterpro").Concat(Process.GetProcessesByName("voicemeeterpro_x64")).FirstOrDefault();
            var profile = Path.Combine(directory, "bigscreen-amplified-mic.xml");
            if (mixer == null)
            {
                mixer = Process.Start(new ProcessStartInfo(@"C:\Program Files (x86)\VB\Voicemeeter\voicemeeterpro.exe", "-l\"" + profile + "\"") { WindowStyle = ProcessWindowStyle.Hidden });
                Thread.Sleep(2500);
            }
            if (mixerId != mixer.Id || !amplified)
            {
                Mixer.Load(profile);
                mixerId = mixer.Id;
                amplified = true;
            }
            var target = Value(bus, "Item ID");
            var wrongSession = rows.Any(row => Value(row, "Type") == "Application" && Value(row, "Direction") == "Capture" &&
                Value(row, "Device State") == "Active" && Value(row, "Name").StartsWith("Bigscreen", StringComparison.OrdinalIgnoreCase) && !Value(row, "Item ID").StartsWith(target));
            if (!bigscreenWasRouted || wrongSession) Run("SoundVolumeView.exe", "/SetAppDefault \"" + target + "\" all Bigscreen.exe");
            bigscreenWasRouted = true;
        }

        private bool SetDefault(Dictionary<string, string> endpoint)
        {
            var direction = Value(endpoint, "Direction");
            if (Value(endpoint, "Default") != direction || Value(endpoint, "Default Multimedia") != direction || Value(endpoint, "Default Communications") != direction)
            {
                Run("SoundVolumeView.exe", "/SetDefault \"" + Value(endpoint, "Item ID") + "\" all");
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

