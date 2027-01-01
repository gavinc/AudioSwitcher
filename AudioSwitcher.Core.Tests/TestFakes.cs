using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AudioSwitcher.Presentation;
using FortyOne.AudioSwitcher;
using Velopack;

namespace AudioSwitcher.Core.Tests;

internal sealed class FakeAudioAdapter : IWindowsAudioAdapter
{
    public List<Dictionary<string, string>> Devices { get; } = new();
    public List<string> ActiveMicApps { get; } = new();
    public List<string> DefaultChanges { get; } = new();
    public List<(string App, string Direction, string? Endpoint)> AppChanges { get; } = new();
    public bool AppSessionReady { get; set; } = true;

    public static Dictionary<string, string> MakeDevice(
        string id, string name, string adapter, string direction,
        string state = "Active", bool isDefault = false, bool isComm = false)
    {
        return new Dictionary<string, string>
        {
            ["Type"] = "Device",
            ["Item ID"] = id,
            ["Direction"] = direction,
            ["Device Name"] = adapter,
            ["Name"] = name,
            ["Device State"] = state,
            ["Default"] = isDefault ? direction : "",
            ["Default Multimedia"] = isDefault ? direction : "",
            ["Default Communications"] = (isDefault || isComm) ? direction : ""
        };
    }

    public List<Dictionary<string, string>> ReadDevices() =>
        Devices.Select(d => new Dictionary<string, string>(d)).ToList();

    public void SetDefault(string endpoint)
    {
        DefaultChanges.Add(endpoint);
        var target = Devices.FirstOrDefault(d => d["Item ID"] == endpoint);
        if (target == null) return;
        var dir = target["Direction"];
        foreach (var d in Devices.Where(d => d["Direction"] == dir))
        {
            var match = d["Item ID"] == endpoint ? dir : "";
            d["Default"] = match;
            d["Default Multimedia"] = match;
            d["Default Communications"] = match;
        }
    }

    public bool SetApplication(string application, string direction, string? endpoint)
    {
        if (!AppSessionReady) return false;
        AppChanges.Add((application, direction, endpoint));
        return true;
    }

    public List<string> ActiveMicrophoneApplications() => new(ActiveMicApps);
}

internal sealed class FakeBroadcastAdapter : IMicrophoneSourceAdapter
{
    public string? SelectedSource { get; set; }
    public bool SucceedOnSelect { get; set; } = true;
    public int SelectAttempts { get; private set; }
    public string? LastError { get; set; }

    public bool IsSourceSelected(string sourceLabel)
    {
        if (SelectedSource == null) return false;
        var ok = BroadcastConnector.NormalizeLabel(SelectedSource) == BroadcastConnector.NormalizeLabel(sourceLabel);
        if (!ok) LastError = "Broadcast still selects a different microphone";
        return ok;
    }

    public bool TrySelectSource(string sourceLabel)
    {
        SelectAttempts++;
        if (!SucceedOnSelect)
        {
            LastError = "Broadcast microphone window is not ready";
            return false;
        }
        SelectedSource = sourceLabel;
        LastError = null;
        return true;
    }
}

internal sealed class FakeSessionDetector : ISessionDetector
{
    public bool VdConnected { get; set; }
    public bool SteamStreaming { get; set; }
    public Dictionary<string, string> ProcessIdentities { get; } = new(StringComparer.OrdinalIgnoreCase);

    public bool IsVirtualDesktopConnected() => VdConnected;
    public bool IsSteamStreaming() => SteamStreaming;
    public string GetProcessIdentity(string application) =>
        ProcessIdentities.TryGetValue(application, out var id) ? id : "";
    public bool IsProcessRunning(string application) =>
        ProcessIdentities.TryGetValue(application, out var id) && !string.IsNullOrEmpty(id);
}

internal sealed class FakeUpdateService : IUpdateService
{
    public bool IsInstalled { get; set; }
    public string CurrentVersion { get; set; } = "3.0.0";
    public string Repository => ReleaseUpdates.Repository;
    public List<string> Logs { get; } = new();
    public Task<UpdateInfo?> CheckAsync() => Task.FromResult<UpdateInfo?>(null);
    public Task DownloadAsync(UpdateInfo update, Action<int> progress) => Task.CompletedTask;
    public void ApplyAndRestart(UpdateInfo update) { }
    public void Log(string message) => Logs.Add(message);
}
