using System;
using System.Collections.Generic;

namespace FortyOne.AudioSwitcher
{
    public sealed class RoutingRule
    {
        public bool Enabled = true;
        public string Name;
        public string Condition;
        public string ActivityApplication;
        public string Playback;
        public string Microphone;

        public static List<RoutingRule> Defaults()
        { return new List<RoutingRule>(); }
    }

    public sealed class RoutingSettings
    {
        public int SchemaVersion = 1;
        public bool Enabled = false;
        public bool PauseForSteam = true;
        public bool UseBroadcast = false;
        public bool KeepDefaultsOnRule = false;
        public List<RoutingRule> Rules = RoutingRule.Defaults();
        public List<ApplicationRoutingRule> ApplicationRules = new List<ApplicationRoutingRule>();
    }

    public sealed class RoutingView
    {
        // Legacy summary fields preserved for backward compatibility
        public string Summary = "";
        public string Devices = "";
        public string Detection = "";
        public string ApplicationNotice = "";
        public List<string> ApplicationResults = new List<string>();
        public List<string> RuleResults = new List<string>();
        public List<string> PlaybackDevices = new List<string>();
        public List<string> MicrophoneDevices = new List<string>();

        // Structured fields for WinUI 3 presentation
        public bool AutomaticRoutingEnabled;
        public int SelectedRuleIndex = -1;
        public string SelectedRuleName = "";
        public string SelectedRuleReason = "";
        public string DesiredPlayback = "";
        public string DesiredMicrophone = "";
        public string ActualPlayback = "";
        public string ActualMicrophone = "";
        public string ActualPlaybackCommunications = "";
        public string ActualMicrophoneCommunications = "";
        public bool RouteFailedOrUnavailable;
        public string RouteFailureReason = "";

        public bool BroadcastEnabled;
        public string BroadcastSourceDesired = "";
        public string BroadcastSourceActual = "";
        public bool BroadcastSynchronized;
        public string BroadcastStatus = "Direct microphone";

        public bool VirtualDesktopConnected;
        public bool SteamStreaming;
        public bool YieldingToSteam;
        public List<string> ActiveMicrophoneApps = new List<string>();
        public List<AudioDeviceInfo> DevicesSnapshot = new List<AudioDeviceInfo>();
        public List<ApplicationRoute> OwnedApplicationRoutes = new List<ApplicationRoute>();
        public DateTime CheckedAt = DateTime.Now;
        public string ConfigRecoveryWarning = "";
    }
}
