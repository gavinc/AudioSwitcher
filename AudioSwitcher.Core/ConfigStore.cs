using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using Newtonsoft.Json;

namespace FortyOne.AudioSwitcher
{
    public sealed class ConfigLoadResult<T>
    {
        public T Value { get; set; }
        public bool LoadedFromPrimary { get; set; }
        public bool RecoveredFromBackup { get; set; }
        public string CorruptBackupPath { get; set; }
        public string Warning { get; set; }
    }

    public sealed class HotKeyEntry
    {
        public int Key { get; set; }
        public int Modifiers { get; set; }
        public Guid DeviceId { get; set; }
        public string DeviceLabel { get; set; } = "";
    }

    public sealed class AppSettingsData
    {
        private readonly Dictionary<string, string> raw;

        public AppSettingsData(Dictionary<string, string> values = null)
        {
            raw = values != null
                ? new Dictionary<string, string>(values, StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            EnsureDefaults();
        }

        public Dictionary<string, string> ToDictionary()
        {
            return new Dictionary<string, string>(raw, StringComparer.OrdinalIgnoreCase);
        }

        private bool GetBool(string key, bool fallback)
        {
            string val;
            bool parsed;
            return raw.TryGetValue(key, out val) && bool.TryParse(val, out parsed) ? parsed : fallback;
        }

        private int GetInt(string key, int fallback)
        {
            string val;
            int parsed;
            return raw.TryGetValue(key, out val) && int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) ? parsed : fallback;
        }

        private Guid GetGuid(string key)
        {
            string val;
            Guid parsed;
            return raw.TryGetValue(key, out val) && Guid.TryParse(val, out parsed) ? parsed : Guid.Empty;
        }

        private string GetString(string key, string fallback)
        {
            string val;
            return raw.TryGetValue(key, out val) && val != null ? val : fallback;
        }

        private void Set(string key, string value) { raw[key] = value ?? ""; }

        public bool CloseToTray { get => GetBool("CloseToTray", true); set => Set("CloseToTray", value.ToString()); }
        public bool StartMinimized { get => GetBool("StartMinimized", false); set => Set("StartMinimized", value.ToString()); }
        public bool AutoStartWithWindows { get => GetBool("AutoStartWithWindows", false); set => Set("AutoStartWithWindows", value.ToString()); }
        public bool DisableHotKeys { get => GetBool("DisableHotKeys", false); set => Set("DisableHotKeys", value.ToString()); }
        public bool EnableQuickSwitch { get => GetBool("EnableQuickSwitch", false); set => Set("EnableQuickSwitch", value.ToString()); }
        public string HotKeysJson { get => GetString("HotKeys", "[]"); set => Set("HotKeys", string.IsNullOrWhiteSpace(value) ? "[]" : value); }
        public string FavouriteDevicesJson { get => GetString("FavouriteDevices", "[]"); set => Set("FavouriteDevices", string.IsNullOrWhiteSpace(value) ? "[]" : value); }
        public int WindowHeight { get => GetInt("WindowHeight", 720); set => Set("WindowHeight", value.ToString(CultureInfo.InvariantCulture)); }
        public int WindowWidth { get => GetInt("WindowWidth", 1040); set => Set("WindowWidth", value.ToString(CultureInfo.InvariantCulture)); }
        public bool CheckForUpdatesOnStartup { get => GetBool("CheckForUpdatesOnStartup", true); set => Set("CheckForUpdatesOnStartup", value.ToString()); }
        public int PollForUpdates { get => GetInt("PollForUpdates", 360); set => Set("PollForUpdates", value.ToString(CultureInfo.InvariantCulture)); }
        public bool UpdateNotificationsEnabled { get => GetBool("UpdateNotificationsEnabled", true); set => Set("UpdateNotificationsEnabled", value.ToString()); }
        public Guid StartupPlaybackDeviceID { get => GetGuid("StartupPlaybackDeviceID"); set => Set("StartupPlaybackDeviceID", value.ToString()); }
        public Guid StartupRecordingDeviceID { get => GetGuid("StartupRecordingDeviceID"); set => Set("StartupRecordingDeviceID", value.ToString()); }
        public bool DualSwitchMode { get => GetBool("DualSwitchMode", false); set => Set("DualSwitchMode", value.ToString()); }
        public bool ShowDisabledDevices { get => GetBool("ShowDisabledDevices", false); set => Set("ShowDisabledDevices", value.ToString()); }
        public bool ShowUnknownDevicesInHotkeyList { get => GetBool("ShowUnknownDevicesInHotkeyList", false); set => Set("ShowUnknownDevicesInHotkeyList", value.ToString()); }
        public bool ShowDisconnectedDevices { get => GetBool("ShowDisconnectedDevices", false); set => Set("ShowDisconnectedDevices", value.ToString()); }
        public bool ShowDPDeviceIconInTray { get => GetBool("ShowDPDeviceIconInTray", false); set => Set("ShowDPDeviceIconInTray", value.ToString()); }
        public string Theme { get => GetString("Theme", "System"); set => Set("Theme", string.IsNullOrWhiteSpace(value) ? "System" : value); }

        public List<Guid> GetFavouriteDevices()
        {
            try { return JsonConvert.DeserializeObject<List<Guid>>(FavouriteDevicesJson) ?? new List<Guid>(); }
            catch { return new List<Guid>(); }
        }

        public void SetFavouriteDevices(IEnumerable<Guid> ids)
        {
            FavouriteDevicesJson = JsonConvert.SerializeObject((ids ?? Enumerable.Empty<Guid>()).Distinct().ToList());
        }

        public List<HotKeyEntry> GetHotKeys()
        {
            try { return JsonConvert.DeserializeObject<List<HotKeyEntry>>(HotKeysJson) ?? new List<HotKeyEntry>(); }
            catch { return new List<HotKeyEntry>(); }
        }

        public void SetHotKeys(IEnumerable<HotKeyEntry> hotkeys)
        {
            HotKeysJson = JsonConvert.SerializeObject((hotkeys ?? Enumerable.Empty<HotKeyEntry>()).ToList());
        }

        private void EnsureDefaults()
        {
            if (!raw.ContainsKey("CloseToTray")) CloseToTray = true;
            if (!raw.ContainsKey("StartMinimized")) StartMinimized = false;
            if (!raw.ContainsKey("AutoStartWithWindows")) AutoStartWithWindows = false;
            if (!raw.ContainsKey("DisableHotKeys")) DisableHotKeys = false;
            if (!raw.ContainsKey("EnableQuickSwitch")) EnableQuickSwitch = false;
            if (!raw.ContainsKey("HotKeys")) HotKeysJson = "[]";
            if (!raw.ContainsKey("FavouriteDevices")) FavouriteDevicesJson = "[]";
            if (!raw.ContainsKey("WindowHeight")) WindowHeight = 720;
            if (!raw.ContainsKey("WindowWidth")) WindowWidth = 1040;
            if (!raw.ContainsKey("CheckForUpdatesOnStartup")) CheckForUpdatesOnStartup = true;
            if (!raw.ContainsKey("PollForUpdates")) PollForUpdates = 360;
            if (!raw.ContainsKey("UpdateNotificationsEnabled")) UpdateNotificationsEnabled = true;
            if (!raw.ContainsKey("StartupPlaybackDeviceID")) StartupPlaybackDeviceID = Guid.Empty;
            if (!raw.ContainsKey("StartupRecordingDeviceID")) StartupRecordingDeviceID = Guid.Empty;
            if (!raw.ContainsKey("DualSwitchMode")) DualSwitchMode = false;
            if (!raw.ContainsKey("ShowDisabledDevices")) ShowDisabledDevices = false;
            if (!raw.ContainsKey("ShowUnknownDevicesInHotkeyList")) ShowUnknownDevicesInHotkeyList = false;
            if (!raw.ContainsKey("ShowDisconnectedDevices")) ShowDisconnectedDevices = false;
            if (!raw.ContainsKey("ShowDPDeviceIconInTray")) ShowDPDeviceIconInTray = false;
        }
    }

    public static class ConfigStore
    {
        public static ConfigLoadResult<RoutingSettings> LoadRoutingSettings(string path)
        {
            var result = LoadJsonWithRecovery(path, () => new RoutingSettings(), raw =>
            {
                var parsed = JsonConvert.DeserializeObject<RoutingSettings>(raw);
                if (parsed == null) throw new JsonSerializationException("Routing settings deserialized to null.");
                if (parsed.Rules == null) parsed.Rules = RoutingRule.Defaults();
                if (parsed.ApplicationRules == null) parsed.ApplicationRules = new List<ApplicationRoutingRule>();
                if (parsed.SchemaVersion <= 0) parsed.SchemaVersion = 1;
                return parsed;
            });
            return result;
        }

        public static void SaveRoutingSettings(string path, RoutingSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (settings.SchemaVersion <= 0) settings.SchemaVersion = 1;
            SaveAtomic(path, JsonConvert.SerializeObject(settings));
        }

        public static ConfigLoadResult<List<ApplicationRoute>> LoadOwnedRoutes(string path)
        {
            return LoadJsonWithRecovery(path, () => new List<ApplicationRoute>(), raw =>
            {
                var parsed = JsonConvert.DeserializeObject<List<ApplicationRoute>>(raw);
                if (parsed == null) throw new JsonSerializationException("Application ownership list deserialized to null.");
                return parsed;
            });
        }

        public static void SaveOwnedRoutes(string path, List<ApplicationRoute> owned)
        {
            SaveAtomic(path, JsonConvert.SerializeObject(owned ?? new List<ApplicationRoute>()));
        }

        public static ConfigLoadResult<AppSettingsData> LoadAppSettings(string path)
        {
            return LoadJsonWithRecovery(path, () => new AppSettingsData(), raw =>
            {
                var dict = JsonConvert.DeserializeObject<Dictionary<string, string>>(raw);
                if (dict == null) throw new JsonSerializationException("Application settings deserialized to null.");
                return new AppSettingsData(dict);
            });
        }

        public static void SaveAppSettings(string path, AppSettingsData settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            SaveAtomic(path, JsonConvert.SerializeObject(settings.ToDictionary(), Formatting.Indented));
        }

        public static void SaveAtomic(string path, string content)
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, content);
            if (File.Exists(path))
                File.Replace(temporary, path, path + ".bak");
            else
                File.Move(temporary, path);
        }

        private static ConfigLoadResult<T> LoadJsonWithRecovery<T>(string path, Func<T> createDefault, Func<string, T> deserialize)
        {
            if (!File.Exists(path))
            {
                return new ConfigLoadResult<T> { Value = createDefault(), LoadedFromPrimary = false };
            }

            try
            {
                var content = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(content)) throw new InvalidDataException("Configuration file is empty.");
                return new ConfigLoadResult<T> { Value = deserialize(content), LoadedFromPrimary = true };
            }
            catch (Exception primaryError)
            {
                string corruptCopy = PreserveCorruptFile(path);
                var backupPath = path + ".bak";
                if (File.Exists(backupPath))
                {
                    try
                    {
                        var backupContent = File.ReadAllText(backupPath);
                        if (!string.IsNullOrWhiteSpace(backupContent))
                        {
                            var recovered = deserialize(backupContent);
                            return new ConfigLoadResult<T>
                            {
                                Value = recovered,
                                RecoveredFromBackup = true,
                                CorruptBackupPath = corruptCopy,
                                Warning = $"{Path.GetFileName(path)} could not be read ({primaryError.Message}). Recovered settings from backup; the unreadable file was preserved at {Path.GetFileName(corruptCopy)}."
                            };
                        }
                    }
                    catch
                    {
                        // Backup also unreadable; fall through without overwriting original/corrupt copy.
                    }
                }

                return new ConfigLoadResult<T>
                {
                    Value = createDefault(),
                    RecoveredFromBackup = false,
                    CorruptBackupPath = corruptCopy,
                    Warning = $"{Path.GetFileName(path)} could not be read ({primaryError.Message}) and no valid backup was available. Preserved the unreadable file at {Path.GetFileName(corruptCopy)} and loaded safe defaults without overwriting your file."
                };
            }
        }

        private static string PreserveCorruptFile(string path)
        {
            try
            {
                var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                var dest = $"{path}.corrupt.{stamp}";
                var counter = 1;
                while (File.Exists(dest))
                {
                    dest = $"{path}.corrupt.{stamp}.{counter++}";
                }
                File.Copy(path, dest, false);
                return dest;
            }
            catch
            {
                return path;
            }
        }
    }

    public static class StartupRegistration
    {
        private const string RunKeyPath = @"SOFTWAREMicrosoftWindowsCurrentVersionRun";
        private const string ValueName = "AudioSwitcher";

        public static bool ApplyAutoStart(bool enabled, out string error)
        {
            error = null;
#if NET10_0_OR_GREATER
            if (!OperatingSystem.IsWindows()) return true;
#endif
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null)
                    {
                        error = "Windows Run registry key is unavailable.";
                        return false;
                    }
                    if (enabled)
                    {
                        key.SetValue(ValueName, """ + ReleaseUpdates.StableExecutable + """);
                    }
                    else if (key.GetValue(ValueName) != null)
                    {
                        key.DeleteValue(ValueName);
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }
}
