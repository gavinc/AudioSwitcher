using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using FortyOne.AudioSwitcher;

namespace AudioSwitcher.Presentation
{
    public sealed class DeviceItemViewModel : ObservableObject
    {
        private string name = "";
        private string adapterName = "";
        private string label = "";
        private string state = "Active";
        private bool isDefault;
        private bool isDefaultMultimedia;
        private bool isDefaultCommunications;
        private string iconKind = "speakers";
        private bool isFavourite;
        private bool isStartupDevice;

        public DeviceItemViewModel(AudioDeviceInfo info)
        {
            Id = info.Id;
            Direction = info.Direction;
            UpdateFrom(info);
        }

        public string Id { get; }
        public string Direction { get; }
        public bool IsCapture => string.Equals(Direction, "Capture", StringComparison.OrdinalIgnoreCase);

        public string Name { get => name; private set => SetProperty(ref name, value); }
        public string AdapterName { get => adapterName; private set => SetProperty(ref adapterName, value); }
        public string Label { get => label; private set => SetProperty(ref label, value); }
        public string State { get => state; private set { if (SetProperty(ref state, value)) { OnPropertyChanged(nameof(IsActive)); OnPropertyChanged(nameof(IconBadges)); } } }
        public bool IsActive => string.Equals(State, "Active", StringComparison.OrdinalIgnoreCase);

        public bool IsDefault { get => isDefault; private set { if (SetProperty(ref isDefault, value)) { OnPropertyChanged(nameof(RoleBadgeText)); OnPropertyChanged(nameof(IconBadges)); } } }
        public bool IsDefaultMultimedia { get => isDefaultMultimedia; private set { if (SetProperty(ref isDefaultMultimedia, value)) OnPropertyChanged(nameof(RoleBadgeText)); } }
        public bool IsDefaultCommunications { get => isDefaultCommunications; private set { if (SetProperty(ref isDefaultCommunications, value)) { OnPropertyChanged(nameof(RoleBadgeText)); OnPropertyChanged(nameof(IconBadges)); } } }

        public string IconKind
        {
            get => iconKind;
            private set { if (SetProperty(ref iconKind, value)) OnPropertyChanged(nameof(IconGlyph)); }
        }
        public string IconGlyph => DeviceGlyphs.ForKind(iconKind);

        public string IconBadges
        {
            get
            {
                var unavailable = !IsActive;
                var favourite = IsFavourite && !string.Equals(State, "Unplugged", StringComparison.OrdinalIgnoreCase);
                return DeviceArtworkRenderer.Badges(favourite, IsDefault, IsDefaultCommunications && !IsDefault, unavailable);
            }
        }

        public bool IsFavourite { get => isFavourite; set { if (SetProperty(ref isFavourite, value)) OnPropertyChanged(nameof(IconBadges)); } }
        public bool IsStartupDevice { get => isStartupDevice; set => SetProperty(ref isStartupDevice, value); }

        public string RoleBadgeText
        {
            get
            {
                if (IsDefault && IsDefaultCommunications) return "Default & Communications";
                if (IsDefault) return "Default";
                if (IsDefaultCommunications) return "Communications";
                return IsActive ? "Available" : State;
            }
        }

        public Guid EndpointGuid
        {
            get
            {
                var dot = Id.LastIndexOf('.');
                var part = dot >= 0 ? Id.Substring(dot + 1) : Id;
                return Guid.TryParse(part, out var g) ? g : Guid.Empty;
            }
        }

        public void UpdateFrom(AudioDeviceInfo info)
        {
            Name = info.Name;
            AdapterName = info.AdapterName;
            Label = info.Label;
            State = info.State;
            IsDefault = info.IsDefault;
            IsDefaultMultimedia = info.IsDefaultMultimedia;
            IsDefaultCommunications = info.IsDefaultCommunications;
            IconKind = info.IconKind;
        }
    }

    public sealed class DevicesViewModel : ObservableObject
    {
        private readonly IWindowsAudioAdapter audio;
        private readonly Func<AppSettingsData> getAppSettings;
        private readonly Action saveAppSettings;
        private readonly Action triggerCheckNow;
        private string actionStatus = "";

        public DevicesViewModel(
            IWindowsAudioAdapter audio,
            Func<AppSettingsData> getAppSettings,
            Action saveAppSettings,
            Action triggerCheckNow)
        {
            this.audio = audio;
            this.getAppSettings = getAppSettings;
            this.saveAppSettings = saveAppSettings;
            this.triggerCheckNow = triggerCheckNow;

            SetDefaultCommand = new RelayCommand(p => SetDeviceDefault(p as DeviceItemViewModel, communicationsOnly: false));
            SetCommunicationsCommand = new RelayCommand(p => SetDeviceDefault(p as DeviceItemViewModel, communicationsOnly: true));
            ToggleFavouriteCommand = new RelayCommand(p => ToggleFavourite(p as DeviceItemViewModel));
            ToggleStartupCommand = new RelayCommand(p => ToggleStartup(p as DeviceItemViewModel));
            RefreshCommand = new RelayCommand(triggerCheckNow);
        }

        public ObservableCollection<DeviceItemViewModel> PlaybackDevices { get; } = new ObservableCollection<DeviceItemViewModel>();
        public ObservableCollection<DeviceItemViewModel> RecordingDevices { get; } = new ObservableCollection<DeviceItemViewModel>();

        public RelayCommand SetDefaultCommand { get; }
        public RelayCommand SetCommunicationsCommand { get; }
        public RelayCommand ToggleFavouriteCommand { get; }
        public RelayCommand ToggleStartupCommand { get; }
        public RelayCommand RefreshCommand { get; }

        public string ActionStatus { get => actionStatus; private set => SetProperty(ref actionStatus, value); }

        // Incremental reconciliation by endpoint ID: preserves existing item instances, selection and focus!
        public void ApplySnapshot(IList<AudioDeviceInfo> devices)
        {
            var settings = getAppSettings();
            var favs = new HashSet<Guid>(settings.GetFavouriteDevices());
            var startupPlay = settings.StartupPlaybackDeviceID;
            var startupRec = settings.StartupRecordingDeviceID;

            bool Include(AudioDeviceInfo d)
            {
                if (d.IsActive) return true;
                if (string.Equals(d.State, "Disabled", StringComparison.OrdinalIgnoreCase)) return settings.ShowDisabledDevices;
                return settings.ShowDisconnectedDevices;
            }

            var playback = devices.Where(d => !d.IsCapture && Include(d))
                .OrderByDescending(d => d.IsDefault).ThenByDescending(d => d.IsActive).ThenBy(d => d.Label, StringComparer.OrdinalIgnoreCase).ToList();
            var recording = devices.Where(d => d.IsCapture && Include(d))
                .OrderByDescending(d => d.IsDefault).ThenByDescending(d => d.IsActive).ThenBy(d => d.Label, StringComparer.OrdinalIgnoreCase).ToList();

            SyncDevices(PlaybackDevices, playback, favs, startupPlay);
            SyncDevices(RecordingDevices, recording, favs, startupRec);
        }

        private static void SyncDevices(ObservableCollection<DeviceItemViewModel> target, List<AudioDeviceInfo> source, HashSet<Guid> favs, Guid startupId)
        {
            var byId = target.ToDictionary(x => x.Id, StringComparer.OrdinalIgnoreCase);
            var desiredIds = new HashSet<string>(source.Select(s => s.Id), StringComparer.OrdinalIgnoreCase);

            for (int i = target.Count - 1; i >= 0; i--)
            {
                if (!desiredIds.Contains(target[i].Id)) target.RemoveAt(i);
            }

            for (int i = 0; i < source.Count; i++)
            {
                var info = source[i];
                if (byId.TryGetValue(info.Id, out var existing))
                {
                    existing.UpdateFrom(info);
                    existing.IsFavourite = existing.EndpointGuid != Guid.Empty && favs.Contains(existing.EndpointGuid);
                    existing.IsStartupDevice = existing.EndpointGuid != Guid.Empty && existing.EndpointGuid == startupId;
                    var curIdx = target.IndexOf(existing);
                    if (curIdx >= 0 && curIdx != i && i < target.Count) target.Move(curIdx, i);
                }
                else
                {
                    var item = new DeviceItemViewModel(info);
                    item.IsFavourite = item.EndpointGuid != Guid.Empty && favs.Contains(item.EndpointGuid);
                    item.IsStartupDevice = item.EndpointGuid != Guid.Empty && item.EndpointGuid == startupId;
                    target.Insert(Math.Min(i, target.Count), item);
                }
            }
        }

        private void SetDeviceDefault(DeviceItemViewModel? device, bool communicationsOnly)
        {
            if (device == null || !device.IsActive) return;
            try
            {
                var settings = getAppSettings();
                if (audio is WindowsAudioAdapter native)
                {
                    if (communicationsOnly)
                    {
                        native.SetDefaultRole(device.Id, 2);
                    }
                    else
                    {
                        native.SetDefaultRole(device.Id, 0);
                        native.SetDefaultRole(device.Id, 1);
                        if (settings.DualSwitchMode) native.SetDefaultRole(device.Id, 2);
                    }
                }
                else
                {
                    audio.SetDefault(device.Id);
                }
                ActionStatus = $"Set {(communicationsOnly ? "communications" : "default")} {(device.IsCapture ? "microphone" : "playback")} to {device.Label}";
                triggerCheckNow();
            }
            catch (Exception ex)
            {
                ActionStatus = "Could not switch device: " + ex.Message;
            }
        }

        private void ToggleFavourite(DeviceItemViewModel? device)
        {
            if (device == null || device.EndpointGuid == Guid.Empty) return;
            var settings = getAppSettings();
            var favs = settings.GetFavouriteDevices();
            if (favs.Contains(device.EndpointGuid))
            {
                favs.Remove(device.EndpointGuid);
                device.IsFavourite = false;
            }
            else
            {
                favs.Add(device.EndpointGuid);
                device.IsFavourite = true;
            }
            settings.SetFavouriteDevices(favs);
            saveAppSettings();
        }

        private void ToggleStartup(DeviceItemViewModel? device)
        {
            if (device == null || device.EndpointGuid == Guid.Empty) return;
            var settings = getAppSettings();
            if (device.IsCapture)
            {
                settings.StartupRecordingDeviceID = settings.StartupRecordingDeviceID == device.EndpointGuid ? Guid.Empty : device.EndpointGuid;
                foreach (var d in RecordingDevices) d.IsStartupDevice = d.EndpointGuid == settings.StartupRecordingDeviceID && d.EndpointGuid != Guid.Empty;
            }
            else
            {
                settings.StartupPlaybackDeviceID = settings.StartupPlaybackDeviceID == device.EndpointGuid ? Guid.Empty : device.EndpointGuid;
                foreach (var d in PlaybackDevices) d.IsStartupDevice = d.EndpointGuid == settings.StartupPlaybackDeviceID && d.EndpointGuid != Guid.Empty;
            }
            saveAppSettings();
        }
    }
}
