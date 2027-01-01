using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using FortyOne.AudioSwitcher;
using Velopack;

namespace AudioSwitcher.Presentation
{
    public interface IUpdateService
    {
        bool IsInstalled { get; }
        string CurrentVersion { get; }
        string Repository { get; }
        Task<UpdateInfo?> CheckAsync();
        Task DownloadAsync(UpdateInfo update, Action<int> progress);
        void ApplyAndRestart(UpdateInfo update);
        void Log(string message);
    }

    public sealed class VelopackUpdateService : IUpdateService
    {
        private readonly string appDataDir;
        public VelopackUpdateService(string appDataDir) { this.appDataDir = appDataDir; }
        public bool IsInstalled => ReleaseUpdates.IsInstalled;
        public string CurrentVersion => ReleaseUpdates.CurrentVersion;
        public string Repository => ReleaseUpdates.Repository;
        public Task<UpdateInfo?> CheckAsync() => ReleaseUpdates.CheckAsync();
        public Task DownloadAsync(UpdateInfo update, Action<int> progress) => ReleaseUpdates.DownloadAsync(update, progress);
        public void ApplyAndRestart(UpdateInfo update) => ReleaseUpdates.ApplyAndRestart(update);
        public void Log(string message) => ReleaseUpdates.Log(message, appDataDir);
    }

    public sealed class HotKeyItemViewModel : ObservableObject
    {
        public HotKeyItemViewModel(HotKeyEntry entry)
        {
            Entry = entry;
        }

        public HotKeyEntry Entry { get; }
        public string DeviceLabel => string.IsNullOrWhiteSpace(Entry.DeviceLabel) ? Entry.DeviceId.ToString() : Entry.DeviceLabel;
        public string ShortcutText => FormatShortcut(Entry.Modifiers, Entry.Key);

        public static string FormatShortcut(int modifiers, int key)
        {
            var parts = new System.Collections.Generic.List<string>();
            if ((modifiers & 2) != 0) parts.Add("Ctrl");
            if ((modifiers & 1) != 0) parts.Add("Alt");
            if ((modifiers & 4) != 0) parts.Add("Shift");
            if ((modifiers & 8) != 0) parts.Add("Win");
            parts.Add($"Key({key})");
            return string.Join(" + ", parts);
        }
    }

    public sealed class SettingsViewModel : ObservableObject
    {
        public static readonly string[] SupportedThemes = { "System", "Light", "Dark" };

        private readonly AppSettingsData settings;
        private readonly Action saveSettings;
        private readonly IUpdateService updateService;
        private readonly Action<string>? onThemeChanged;
        private readonly Action? onHotKeysChanged;
        private readonly Action? onDeviceFilterChanged;

        private UpdateInfo? pendingUpdate;
        private string updateStatus = "Not checked yet";
        private string availableVersion = "";
        private bool isCheckingForUpdates;
        private bool isDownloadingUpdate;
        private int downloadProgress;
        private string startupRegistrationError = "";

        public SettingsViewModel(
            AppSettingsData settings,
            Action saveSettings,
            IUpdateService updateService,
            Action<string>? onThemeChanged = null,
            Action? onHotKeysChanged = null,
            Action? onDeviceFilterChanged = null)
        {
            this.settings = settings;
            this.saveSettings = saveSettings;
            this.updateService = updateService;
            this.onThemeChanged = onThemeChanged;
            this.onHotKeysChanged = onHotKeysChanged;
            this.onDeviceFilterChanged = onDeviceFilterChanged;

            foreach (var hk in settings.GetHotKeys()) HotKeys.Add(new HotKeyItemViewModel(hk));

            CheckForUpdatesCommand = new AsyncRelayCommand(CheckForUpdatesAsync);
            InstallUpdateCommand = new AsyncRelayCommand(InstallUpdateAsync, () => CanInstallUpdate);
            RemoveHotKeyCommand = new RelayCommand(p => RemoveHotKey(p as HotKeyItemViewModel));
            ClearHotKeysCommand = new RelayCommand(ClearHotKeys, () => HotKeys.Count > 0);
        }

        public ObservableCollection<HotKeyItemViewModel> HotKeys { get; } = new ObservableCollection<HotKeyItemViewModel>();
        public AsyncRelayCommand CheckForUpdatesCommand { get; }
        public AsyncRelayCommand InstallUpdateCommand { get; }
        public RelayCommand RemoveHotKeyCommand { get; }
        public RelayCommand ClearHotKeysCommand { get; }

        public bool CloseToTray { get => settings.CloseToTray; set { if (settings.CloseToTray != value) { settings.CloseToTray = value; saveSettings(); OnPropertyChanged(); } } }
        public bool StartMinimized { get => settings.StartMinimized; set { if (settings.StartMinimized != value) { settings.StartMinimized = value; saveSettings(); OnPropertyChanged(); } } }
        public bool DualSwitchMode { get => settings.DualSwitchMode; set { if (settings.DualSwitchMode != value) { settings.DualSwitchMode = value; saveSettings(); OnPropertyChanged(); } } }
        public bool EnableQuickSwitch { get => settings.EnableQuickSwitch; set { if (settings.EnableQuickSwitch != value) { settings.EnableQuickSwitch = value; saveSettings(); OnPropertyChanged(); } } }
        public bool ShowDPDeviceIconInTray { get => settings.ShowDPDeviceIconInTray; set { if (settings.ShowDPDeviceIconInTray != value) { settings.ShowDPDeviceIconInTray = value; saveSettings(); OnPropertyChanged(); } } }
        public bool ShowDisabledDevices { get => settings.ShowDisabledDevices; set { if (settings.ShowDisabledDevices != value) { settings.ShowDisabledDevices = value; saveSettings(); OnPropertyChanged(); onDeviceFilterChanged?.Invoke(); } } }
        public bool ShowDisconnectedDevices { get => settings.ShowDisconnectedDevices; set { if (settings.ShowDisconnectedDevices != value) { settings.ShowDisconnectedDevices = value; saveSettings(); OnPropertyChanged(); onDeviceFilterChanged?.Invoke(); } } }
        public bool DisableHotKeys { get => settings.DisableHotKeys; set { if (settings.DisableHotKeys != value) { settings.DisableHotKeys = value; saveSettings(); OnPropertyChanged(); onHotKeysChanged?.Invoke(); } } }
        public bool CheckForUpdatesOnStartup { get => settings.CheckForUpdatesOnStartup; set { if (settings.CheckForUpdatesOnStartup != value) { settings.CheckForUpdatesOnStartup = value; saveSettings(); OnPropertyChanged(); } } }
        public bool UpdateNotificationsEnabled { get => settings.UpdateNotificationsEnabled; set { if (settings.UpdateNotificationsEnabled != value) { settings.UpdateNotificationsEnabled = value; saveSettings(); OnPropertyChanged(); } } }

        public int PollForUpdates
        {
            get => settings.PollForUpdates;
            set
            {
                var clamped = Math.Max(0, Math.Min(10080, value));
                if (settings.PollForUpdates != clamped)
                {
                    settings.PollForUpdates = clamped;
                    saveSettings();
                    OnPropertyChanged();
                }
            }
        }

        public string Theme
        {
            get => settings.Theme;
            set
            {
                var normalized = SupportedThemes.Contains(value) ? value : "System";
                if (settings.Theme != normalized)
                {
                    settings.Theme = normalized;
                    saveSettings();
                    OnPropertyChanged();
                    onThemeChanged?.Invoke(normalized);
                }
            }
        }

        public bool AutoStartWithWindows
        {
            get => settings.AutoStartWithWindows;
            set
            {
                if (settings.AutoStartWithWindows == value) return;
                if (StartupRegistration.ApplyAutoStart(value, out var error))
                {
                    StartupRegistrationError = "";
                    settings.AutoStartWithWindows = value;
                    saveSettings();
                    OnPropertyChanged();
                }
                else
                {
                    StartupRegistrationError = "Could not update Windows startup entry: " + error;
                    OnPropertyChanged();
                }
            }
        }

        public string StartupRegistrationError { get => startupRegistrationError; private set => SetProperty(ref startupRegistrationError, value); }
        public string CurrentVersion => updateService.CurrentVersion;
        public string RepositoryUrl => updateService.Repository;
        public bool IsManagedInstall => updateService.IsInstalled;
        public string UpdateStatus { get => updateStatus; private set => SetProperty(ref updateStatus, value); }
        public string AvailableVersion { get => availableVersion; private set => SetProperty(ref availableVersion, value); }
        public bool IsCheckingForUpdates { get => isCheckingForUpdates; private set => SetProperty(ref isCheckingForUpdates, value); }
        public bool IsDownloadingUpdate { get => isDownloadingUpdate; private set => SetProperty(ref isDownloadingUpdate, value); }
        public int DownloadProgress { get => downloadProgress; private set => SetProperty(ref downloadProgress, value); }
        public bool CanInstallUpdate => pendingUpdate != null && !isDownloadingUpdate;

        public async Task CheckForUpdatesAsync()
        {
            IsCheckingForUpdates = true;
            UpdateStatus = "Checking GitHub Releases…";
            try
            {
                var info = await updateService.CheckAsync();
                pendingUpdate = info;
                if (info == null)
                {
                    AvailableVersion = "";
                    UpdateStatus = $"Up to date ({CurrentVersion})";
                    updateService.Log($"Up to date: {CurrentVersion}");
                }
                else
                {
                    AvailableVersion = info.TargetFullRelease.Version.ToString();
                    UpdateStatus = $"Update available: {AvailableVersion}. Click Install Update when ready.";
                    updateService.Log($"Update available: {AvailableVersion}");
                }
            }
            catch (Exception ex)
            {
                pendingUpdate = null;
                AvailableVersion = "";
                UpdateStatus = ex.Message;
                updateService.Log("Update check failed: " + ex.Message);
            }
            finally
            {
                IsCheckingForUpdates = false;
                OnPropertyChanged(nameof(CanInstallUpdate));
                InstallUpdateCommand.RaiseCanExecuteChanged();
            }
        }

        public async Task InstallUpdateAsync()
        {
            if (pendingUpdate == null) return;
            IsDownloadingUpdate = true;
            DownloadProgress = 0;
            UpdateStatus = $"Downloading {AvailableVersion}…";
            OnPropertyChanged(nameof(CanInstallUpdate));
            InstallUpdateCommand.RaiseCanExecuteChanged();
            try
            {
                await updateService.DownloadAsync(pendingUpdate, p => DownloadProgress = p);
                UpdateStatus = "Applying update and restarting…";
                updateService.Log($"Installing update: {AvailableVersion}");
                updateService.ApplyAndRestart(pendingUpdate);
            }
            catch (Exception ex)
            {
                UpdateStatus = "Update failed: " + ex.Message;
                updateService.Log("Update install failed: " + ex.Message);
            }
            finally
            {
                IsDownloadingUpdate = false;
                OnPropertyChanged(nameof(CanInstallUpdate));
                InstallUpdateCommand.RaiseCanExecuteChanged();
            }
        }

        public void AddHotKey(HotKeyEntry entry)
        {
            HotKeys.Add(new HotKeyItemViewModel(entry));
            PersistHotKeys();
        }

        private void RemoveHotKey(HotKeyItemViewModel? item)
        {
            if (item == null) return;
            HotKeys.Remove(item);
            PersistHotKeys();
        }

        private void ClearHotKeys()
        {
            HotKeys.Clear();
            PersistHotKeys();
        }

        private void PersistHotKeys()
        {
            settings.SetHotKeys(HotKeys.Select(h => h.Entry));
            saveSettings();
            ClearHotKeysCommand.RaiseCanExecuteChanged();
            onHotKeysChanged?.Invoke();
        }
    }
}
