using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;

namespace FortyOne.AudioSwitcher
{
    public sealed class ApplicationRoutingRule
    {
        public bool Enabled = true;
        public string Name;
        public string Application;
        public string Condition = "Devices available";
        public string Direction = "Capture";
        public string Device;
        public bool DuringSteam = true;
        public bool EnforceRepeatedly = false;
    }

    public sealed class ApplicationRoute
    {
        public string Application;
        public string Direction;
        public string Target;
        public bool EnforceRepeatedly;
        public string PolicyToken;
        [JsonIgnore]
        public string Key { get { return (Application ?? "").ToLowerInvariant() + "|" + (Direction ?? ""); } }
    }

    public static class ApplicationRouting
    {
        public static bool ValidApplication(string application)
        {
            return application != null &&
                   Regex.IsMatch(application, @"^[\p{L}\p{N}_ .()\-]+\.exe$", RegexOptions.IgnoreCase) &&
                   Path.GetFileName(application) == application;
        }

        public static bool ProtectedApplication(string application)
        {
            return new[] { "steam.exe", "steamwebhelper.exe", "streaming_client.exe", "streaming_client64.exe", "steamservice.exe" }
                .Contains(application, StringComparer.OrdinalIgnoreCase);
        }

        public static bool ShouldRelease(ApplicationRoute previous, List<ApplicationRoute> desired, List<ApplicationRoutingRule> rules, bool steam)
        {
            if (desired.Any(r => r.Key == previous.Key)) return false;
            if (steam && (ProtectedApplication(previous.Application) || (rules ?? new List<ApplicationRoutingRule>()).Any(r =>
                string.Equals(r.Application, previous.Application, StringComparison.OrdinalIgnoreCase) &&
                r.Direction == previous.Direction && !r.DuringSteam))) return false;
            return true;
        }

        public static List<ApplicationRoute> Plan(
            List<ApplicationRoutingRule> rules,
            List<Dictionary<string, string>> devices,
            bool vd,
            bool steam,
            List<string> results)
        {
            var routes = new List<ApplicationRoute>();
            var claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var rule in rules ?? new List<ApplicationRoutingRule>())
            {
                string status;
                if (!rule.Enabled) status = "Disabled";
                else if (!ValidApplication(rule.Application)) status = "Choose an executable filename";
                else if (rule.Direction != "Capture" && rule.Direction != "Render") status = "Choose input or output";
                else if (rule.Condition != "VD connected" && rule.Condition != "Devices available") status = "Unknown condition";
                else if (steam && ProtectedApplication(rule.Application)) status = "Steam owns this application";
                else if (steam && !rule.DuringSteam) status = "Yielding during Steam streaming";
                else if (rule.Condition == "VD connected" && !vd) status = "VD disconnected";
                else
                {
                    var matches = devices.Where(row =>
                        RoutingEngine.Value(row, "Direction") == rule.Direction &&
                        RoutingEngine.DeviceLabel(row).Equals(rule.Device, StringComparison.OrdinalIgnoreCase)).ToList();
                    var key = rule.Application + "|" + rule.Direction;
                    if (matches.Count == 0) status = "Device unavailable";
                    else if (matches.Count > 1) status = "Ambiguous device name";
                    else if (!claimed.Add(key)) status = "Ready, lower priority";
                    else
                    {
                        routes.Add(new ApplicationRoute
                        {
                            Application = rule.Application,
                            Direction = rule.Direction,
                            Target = RoutingEngine.Value(matches[0], "Item ID"),
                            EnforceRepeatedly = rule.EnforceRepeatedly,
                            PolicyToken = JsonConvert.SerializeObject(rule) + "|" + results.Count
                        });
                        status = "Preference requested; app may need restart";
                    }
                }
                results.Add(status);
            }
            return routes;
        }
    }
}
