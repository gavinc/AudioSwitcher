using System;
using FortyOne.AudioSwitcher;

namespace AudioSwitcher.Presentation
{
    public sealed class IntegrationsViewModel : ObservableObject
    {
        private readonly Action<bool> setUseBroadcast;
        private bool useBroadcast;
        private string broadcastVersionStatus = "Checking…";
        private bool isBroadcastVersionSupported;
        private string desiredSource = "—";
        private string actualSource = "—";
        private bool isSynchronized;
        private string syncStatusMessage = "Direct microphone";

        public IntegrationsViewModel(bool initialUseBroadcast, Action<bool> setUseBroadcast)
        {
            this.setUseBroadcast = setUseBroadcast;
            useBroadcast = initialUseBroadcast;
            RefreshEnvironment();
        }

        public bool UseBroadcast
        {
            get => useBroadcast;
            set
            {
                if (SetProperty(ref useBroadcast, value))
                    setUseBroadcast(value);
            }
        }

        public string BroadcastVersionStatus { get => broadcastVersionStatus; private set => SetProperty(ref broadcastVersionStatus, value); }
        public bool IsBroadcastVersionSupported { get => isBroadcastVersionSupported; private set => SetProperty(ref isBroadcastVersionSupported, value); }
        public string DesiredSource { get => desiredSource; private set => SetProperty(ref desiredSource, value); }
        public string ActualSource { get => actualSource; private set => SetProperty(ref actualSource, value); }
        public bool IsSynchronized { get => isSynchronized; private set => SetProperty(ref isSynchronized, value); }
        public string SyncStatusMessage { get => syncStatusMessage; private set => SetProperty(ref syncStatusMessage, value); }

        public void RefreshEnvironment()
        {
            if (BroadcastConnector.IsSupportedVersionInstalled(out var ver, out var reason))
            {
                IsBroadcastVersionSupported = true;
                BroadcastVersionStatus = $"NVIDIA Broadcast {ver} detected (supported 1.4.x native control IDs 1006/1075).";
            }
            else
            {
                IsBroadcastVersionSupported = false;
                BroadcastVersionStatus = string.IsNullOrWhiteSpace(ver)
                    ? (reason ?? "NVIDIA Broadcast is not installed.")
                    : $"Detected NVIDIA Broadcast {ver}. {reason}";
            }
        }

        public void SyncUseBroadcastFromOutside(bool enabled)
        {
            if (useBroadcast != enabled)
            {
                useBroadcast = enabled;
                OnPropertyChanged(nameof(UseBroadcast));
            }
        }

        public void ApplyUpdate(RoutingView view)
        {
            SyncUseBroadcastFromOutside(view.BroadcastEnabled);
            DesiredSource = string.IsNullOrWhiteSpace(view.BroadcastSourceDesired) ? "—" : view.BroadcastSourceDesired;
            ActualSource = string.IsNullOrWhiteSpace(view.BroadcastSourceActual) ? (view.BroadcastSynchronized ? DesiredSource : "Not verified") : view.BroadcastSourceActual;
            IsSynchronized = view.BroadcastSynchronized;
            SyncStatusMessage = view.BroadcastStatus ?? "Direct microphone";
        }
    }
}
