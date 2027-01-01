using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using FortyOne.AudioSwitcher;

namespace AudioSwitcher.Presentation
{
    public sealed class DiagnosticsViewModel : ObservableObject
    {
        private const int MaxEntries = 300;
        private readonly string appDataDirectory;
        private string configRecoveryWarning = "";
        private string latestDetection = "";
        private string latestSummary = "";

        public DiagnosticsViewModel(string appDataDirectory)
        {
            this.appDataDirectory = appDataDirectory;
            LoadInitialLogs();
        }

        public string SettingsDirectory => appDataDirectory;
        public ObservableCollection<string> RoutingLogEntries { get; } = new ObservableCollection<string>();
        public ObservableCollection<string> UpdateLogEntries { get; } = new ObservableCollection<string>();

        public string ConfigRecoveryWarning { get => configRecoveryWarning; private set { if (SetProperty(ref configRecoveryWarning, value)) OnPropertyChanged(nameof(HasConfigRecoveryWarning)); } } public bool HasConfigRecoveryWarning => !string.IsNullOrWhiteSpace(configRecoveryWarning);
        public string LatestDetection { get => latestDetection; private set => SetProperty(ref latestDetection, value); }
        public string LatestSummary { get => latestSummary; private set => SetProperty(ref latestSummary, value); }

        public void LoadInitialLogs()
        {
            LoadTail(Path.Combine(appDataDirectory, "Routing.log"), RoutingLogEntries);
            LoadTail(Path.Combine(appDataDirectory, "Updates.log"), UpdateLogEntries);
        }

        public void AppendRoutingLog(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return;
            RoutingLogEntries.Insert(0, line);
            while (RoutingLogEntries.Count > MaxEntries) RoutingLogEntries.RemoveAt(RoutingLogEntries.Count - 1);
        }

        public void ApplyUpdate(RoutingView view)
        {
            LatestSummary = view.Summary ?? "";
            LatestDetection = view.Detection ?? "";
            ConfigRecoveryWarning = view.ConfigRecoveryWarning ?? "";
        }

        public string BuildDiagnosticsSummary(bool includeDeviceNames = false)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"AudioSwitcher {ReleaseUpdates.CurrentVersion}");
            sb.AppendLine($"OS: {Environment.OSVersion}");
            sb.AppendLine($"Runtime: {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}");
            sb.AppendLine($"Managed install: {ReleaseUpdates.IsInstalled}");
            sb.AppendLine($"Summary: {LatestSummary}");
            sb.AppendLine($"Detection: {LatestDetection}");
            if (!string.IsNullOrWhiteSpace(ConfigRecoveryWarning))
                sb.AppendLine($"Config recovery warning: {ConfigRecoveryWarning}");
            if (includeDeviceNames)
            {
                sb.AppendLine("--- Recent routing log ---");
                foreach (var entry in RoutingLogEntries.Take(25)) sb.AppendLine(entry);
            }
            return sb.ToString();
        }

        private static void LoadTail(string path, ObservableCollection<string> target)
        {
            if (!File.Exists(path)) return;
            try
            {
                var lines = File.ReadLines(path).TakeLast(MaxEntries).Reverse();
                target.Clear();
                foreach (var l in lines) target.Add(l);
            }
            catch { }
        }
    }
}
