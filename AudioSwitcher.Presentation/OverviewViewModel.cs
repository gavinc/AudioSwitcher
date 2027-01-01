using System;
using System.Linq;
using FortyOne.AudioSwitcher;

namespace AudioSwitcher.Presentation
{
    public sealed class OverviewViewModel : ObservableObject
    {
        private bool automaticRoutingEnabled;
        private string summary = "Checking audio devices…";
        private string selectedRuleName = "None";
        private string selectedRuleReason = "";
        private string standardPairSummary = "Not configured";
        private string desiredPlayback = "—";
        private string desiredMicrophone = "—";
        private string actualPlayback = "Checking…";
        private string actualMicrophone = "Checking…";
        private string actualPlaybackCommunications = "";
        private string actualMicrophoneCommunications = "";
        private bool hasFailure;
        private string failureMessage = "";
        private bool isYieldingToSteam;
        private string yieldMessage = "";
        private bool broadcastEnabled;
        private bool broadcastSynchronized;
        private string broadcastSourceDesired = "";
        private string broadcastSourceActual = "";
        private string broadcastStatus = "Direct microphone";
        private string virtualDesktopStatus = "Disconnected";
        private string steamStatus = "Inactive";
        private string activeMicrophoneAppsText = "None detected";
        private string lastCheckedText = "—";
        private string applicationNotice = "";
        private string configRecoveryWarning = "";

        private readonly Action<bool> setAutomaticRouting;

        public OverviewViewModel(Action<bool> setAutomaticRouting, Action triggerCheckNow)
        {
            this.setAutomaticRouting = setAutomaticRouting;
            CheckNowCommand = new RelayCommand(triggerCheckNow);
        }

        public RelayCommand CheckNowCommand { get; }

        public bool AutomaticRoutingEnabled
        {
            get => automaticRoutingEnabled;
            set
            {
                if (SetProperty(ref automaticRoutingEnabled, value))
                    setAutomaticRouting(value);
            }
        }

        public string Summary { get => summary; private set => SetProperty(ref summary, value); }
        public string SelectedRuleName { get => selectedRuleName; private set => SetProperty(ref selectedRuleName, value); }
        public string SelectedRuleReason { get => selectedRuleReason; private set => SetProperty(ref selectedRuleReason, value); }
        public string StandardPairSummary { get => standardPairSummary; private set => SetProperty(ref standardPairSummary, value); }
        public string DesiredPlayback { get => desiredPlayback; private set => SetProperty(ref desiredPlayback, value); }
        public string DesiredMicrophone { get => desiredMicrophone; private set => SetProperty(ref desiredMicrophone, value); }
        public string ActualPlayback { get => actualPlayback; private set => SetProperty(ref actualPlayback, value); }
        public string ActualMicrophone { get => actualMicrophone; private set => SetProperty(ref actualMicrophone, value); }
        public string ActualPlaybackCommunications { get => actualPlaybackCommunications; private set => SetProperty(ref actualPlaybackCommunications, value); }
        public string ActualMicrophoneCommunications { get => actualMicrophoneCommunications; private set => SetProperty(ref actualMicrophoneCommunications, value); }
        public bool HasFailure { get => hasFailure; private set => SetProperty(ref hasFailure, value); }
        public string FailureMessage { get => failureMessage; private set => SetProperty(ref failureMessage, value); }
        public bool IsYieldingToSteam { get => isYieldingToSteam; private set => SetProperty(ref isYieldingToSteam, value); }
        public string YieldMessage { get => yieldMessage; private set => SetProperty(ref yieldMessage, value); }
        public bool BroadcastEnabled { get => broadcastEnabled; private set => SetProperty(ref broadcastEnabled, value); }
        public bool BroadcastSynchronized { get => broadcastSynchronized; private set => SetProperty(ref broadcastSynchronized, value); }
        public string BroadcastSourceDesired { get => broadcastSourceDesired; private set => SetProperty(ref broadcastSourceDesired, value); }
        public string BroadcastSourceActual { get => broadcastSourceActual; private set => SetProperty(ref broadcastSourceActual, value); }
        public string BroadcastStatus { get => broadcastStatus; private set => SetProperty(ref broadcastStatus, value); }
        public string VirtualDesktopStatus { get => virtualDesktopStatus; private set => SetProperty(ref virtualDesktopStatus, value); }
        public string SteamStatus { get => steamStatus; private set => SetProperty(ref steamStatus, value); }
        public string ActiveMicrophoneAppsText { get => activeMicrophoneAppsText; private set => SetProperty(ref activeMicrophoneAppsText, value); }
        public string LastCheckedText { get => lastCheckedText; private set => SetProperty(ref lastCheckedText, value); }
        public string ApplicationNotice { get => applicationNotice; private set => SetProperty(ref applicationNotice, value); }
        public string ConfigRecoveryWarning { get => configRecoveryWarning; private set => SetProperty(ref configRecoveryWarning, value); }
        public bool HasConfigRecoveryWarning => !string.IsNullOrWhiteSpace(configRecoveryWarning);

        public void SyncFromSettings(RoutingSettings settings) { var std = settings.Rules?.LastOrDefault(r => string.Equals(r.Condition, "Devices available", StringComparison.Ordinal)); StandardPairSummary = std == null ? "Not configured" : $"Out: {std.Playback} · In: {std.Microphone}";
            if (automaticRoutingEnabled != settings.Enabled)
            {
                automaticRoutingEnabled = settings.Enabled;
                OnPropertyChanged(nameof(AutomaticRoutingEnabled));
            }
        }

        public void ApplyUpdate(RoutingView view)
        {
            if (automaticRoutingEnabled != view.AutomaticRoutingEnabled)
            {
                automaticRoutingEnabled = view.AutomaticRoutingEnabled;
                OnPropertyChanged(nameof(AutomaticRoutingEnabled));
            }

            Summary = string.IsNullOrWhiteSpace(view.Summary) ? "Checking audio devices…" : view.Summary;
            SelectedRuleName = view.SelectedRuleIndex >= 0
                ? $"#{view.SelectedRuleIndex + 1} — {view.SelectedRuleName}"
                : (view.YieldingToSteam ? "Yielded to Steam Remote Play" : (view.AutomaticRoutingEnabled ? "No rule matched" : "Automatic routing paused"));
            SelectedRuleReason = view.SelectedRuleReason ?? "";

            DesiredPlayback = string.IsNullOrWhiteSpace(view.DesiredPlayback) ? "No override active" : view.DesiredPlayback;
            DesiredMicrophone = string.IsNullOrWhiteSpace(view.DesiredMicrophone) ? "No override active" : view.DesiredMicrophone;
            ActualPlayback = string.IsNullOrWhiteSpace(view.ActualPlayback) ? "Unavailable" : view.ActualPlayback;
            ActualMicrophone = string.IsNullOrWhiteSpace(view.ActualMicrophone) ? "Unavailable" : view.ActualMicrophone;
            ActualPlaybackCommunications = view.ActualPlaybackCommunications ?? "";
            ActualMicrophoneCommunications = view.ActualMicrophoneCommunications ?? "";

            HasFailure = view.RouteFailedOrUnavailable || (view.BroadcastEnabled && view.SelectedRuleIndex >= 0 && !view.BroadcastSynchronized);
            FailureMessage = view.RouteFailedOrUnavailable
                ? view.RouteFailureReason
                : (view.BroadcastEnabled && view.SelectedRuleIndex >= 0 && !view.BroadcastSynchronized ? view.BroadcastStatus : "");

            IsYieldingToSteam = view.YieldingToSteam;
            YieldMessage = view.YieldingToSteam
                ? "Detected active Steam Remote Play stream. AudioSwitcher is yielding default-device control so Steam can manage its own audio."
                : "";

            BroadcastEnabled = view.BroadcastEnabled;
            BroadcastSynchronized = view.BroadcastSynchronized;
            BroadcastSourceDesired = view.BroadcastSourceDesired ?? "";
            BroadcastSourceActual = string.IsNullOrWhiteSpace(view.BroadcastSourceActual) ? "Not verified" : view.BroadcastSourceActual;
            BroadcastStatus = view.BroadcastStatus ?? "Direct microphone";

            VirtualDesktopStatus = view.VirtualDesktopConnected ? "Headset stream connected (TCP 38820/38830/38840)" : "Not connected";
            SteamStatus = view.SteamStreaming ? "Remote Play stream active" : "Inactive";
            ActiveMicrophoneAppsText = view.ActiveMicrophoneApps != null && view.ActiveMicrophoneApps.Count > 0
                ? string.Join(", ", view.ActiveMicrophoneApps)
                : "None detected";
            LastCheckedText = view.CheckedAt.ToString("HH:mm:ss");
            ApplicationNotice = view.ApplicationNotice ?? "";
            if (SetProperty(ref configRecoveryWarning, view.ConfigRecoveryWarning ?? "", nameof(ConfigRecoveryWarning)))
            {
                OnPropertyChanged(nameof(HasConfigRecoveryWarning));
            }
        }
    }
}
