using System;
using System.Collections.Generic;
using System.IO;
using FortyOne.AudioSwitcher;
using Xunit;

namespace AudioSwitcher.Core.Tests;

public sealed class RoutingAndBroadcastTests
{
    [Theory]
    [InlineData(" TCP 192.168.1.2:38810 192.168.1.3:4000 ESTABLISHED 123", new[] { "123" }, false)]
    [InlineData(" TCP 192.168.1.2:38820 192.168.1.3:4000 ESTABLISHED 123", new[] { "123" }, true)]
    [InlineData(" TCP 192.168.1.2:38830 192.168.1.3:4000 ESTABLISHED 123", new[] { "123" }, true)]
    [InlineData(" TCP 192.168.1.2:38840 192.168.1.3:4000 ESTABLISHED 123", new[] { "123" }, true)]
    [InlineData(" TCP 192.168.1.2:38830 192.168.1.3:4000 ESTABLISHED 456", new[] { "123" }, false)]
    [InlineData(" TCP 192.168.1.2:38820 192.168.1.3:4000 LISTENING 123", new[] { "123" }, false)]
    public void VirtualDesktopDetectionRequiresStreamerMediaPorts(string netstat, string[] pids, bool expected)
    {
        Assert.Equal(expected, RoutingEngine.HasVirtualDesktopStream(netstat, pids));
    }

    [Fact]
    public void SteamStreamDetectionDistinguishesActiveStoppedAndStaleLogs()
    {
        var started = new DateTime(2026, 12, 28, 10, 0, 0);
        var startLine = "[2026-12-28 10:01:00][1] >>> Starting desktop stream";
        var stopLine = "[2026-12-28 10:03:00][2] >>> Stopped desktop stream";

        Assert.True(RoutingEngine.HasSteamStream(startLine, started));
        Assert.False(RoutingEngine.HasSteamStream(startLine + Environment.NewLine + stopLine, started));
        Assert.False(RoutingEngine.HasSteamStream("[2026-12-27 10:01:00][1] >>> Starting desktop stream", started));
        Assert.False(RoutingEngine.HasSteamStream("Game Recording - game stopped", started));
        Assert.False(RoutingEngine.ShouldYieldToSteam(true, false));
        Assert.True(RoutingEngine.ShouldYieldToSteam(true, true));
        Assert.False(RoutingEngine.ShouldYieldToSteam(false, true));
    }

    [Fact]
    public void BroadcastLabelNormalizationAndUniqueMatchFailSafely()
    {
        Assert.Equal("MICROPHONE (EXAMPLE USB)", BroadcastConnector.NormalizeLabel("  Microphone (2- Example USB)  "));
        var labels = new[] { "Microphone (2- Example USB)", "Microphone (Virtual Device)" };
        Assert.Equal(0, BroadcastConnector.UniqueSourceIndex(labels, "Microphone (Example USB)"));
        Assert.Equal(1, BroadcastConnector.UniqueSourceIndex(labels, "Microphone (Virtual Device)"));
        Assert.Equal(-1, BroadcastConnector.UniqueSourceIndex(labels, "Microphone (Missing)"));
        Assert.Equal(-1, BroadcastConnector.UniqueSourceIndex(new[] { "Microphone (Example USB)", "Microphone (2- Example USB)" }, "Microphone (Example USB)"));
        Assert.Equal(-1, BroadcastConnector.UniqueSourceIndex(labels, ""));
    }

    [Fact]
    public void BroadcastRetryDelaysFailureAndBypassesDelayOnSourceChange()
    {
        var retry = new SourceSelectionRetry();
        var t0 = new DateTime(2027, 1, 1, 20, 0, 0, DateTimeKind.Utc);
        Assert.True(retry.NeedsAttempt("source-a", t0));
        retry.Record("source-a", t0, false);
        Assert.False(retry.NeedsAttempt("source-a", t0.AddSeconds(5)));
        Assert.True(retry.NeedsAttempt("source-a", t0.AddSeconds(10)));
        Assert.True(retry.NeedsAttempt("source-b", t0.AddSeconds(1)));
        retry.Record("source-a", t0, true);
        Assert.True(retry.NeedsAttempt("source-a", t0.AddSeconds(1)));
        retry.Clear();
        Assert.True(retry.NeedsAttempt("source-a", t0));
    }

    [Fact]
    public void BroadcastFailureFallsBackToDirectMicAndRetriesAfterDelay()
    {
        var dir = Path.Combine(Path.GetTempPath(), "as-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var audio = new FakeAudioAdapter();
            audio.Devices.Add(FakeAudioAdapter.MakeDevice("{0.0.0.00000000}.{11111111-1111-1111-1111-111111111111}", "Speakers", "Example USB", "Render", "Active", isDefault: true));
            audio.Devices.Add(FakeAudioAdapter.MakeDevice("{0.0.1.00000000}.{22222222-2222-2222-2222-222222222222}", "Microphone", "Example USB", "Capture", "Active", isDefault: true));
            audio.Devices.Add(FakeAudioAdapter.MakeDevice("{0.0.1.00000000}.{33333333-3333-3333-3333-333333333333}", "NV Broadcast Microphone", "NVIDIA Broadcast", "Capture", "Active"));

            var broadcast = new FakeBroadcastAdapter { SucceedOnSelect = false };
            var detector = new FakeSessionDetector();
            var now = new DateTime(2027, 1, 1, 21, 0, 0, DateTimeKind.Utc);

            using var engine = new RoutingEngine(dir, audio, broadcast, detector, () => now);
            engine.SaveSettings(new RoutingSettings
            {
                Enabled = true,
                UseBroadcast = true,
                KeepDefaultsOnRule = true,
                Rules = new List<RoutingRule>
                {
                    new() { Enabled = true, Name = "Desk", Condition = "Devices available", Playback = "Speakers (Example USB)", Microphone = "Microphone (Example USB)" }
                }
            });

            var v1 = engine.EvaluateOnce();
            Assert.False(v1.BroadcastSynchronized);
            Assert.Contains("using direct microphone", v1.BroadcastStatus);
            Assert.Equal("Microphone (Example USB)", v1.ActualMicrophone);
            Assert.Equal(1, broadcast.SelectAttempts);

            // Within 10s bounded delay: no redundant retry
            now = now.AddSeconds(5);
            engine.EvaluateOnce();
            Assert.Equal(1, broadcast.SelectAttempts);

            // After 10s delay with Broadcast now ready: retries, verifies readback, routes through Broadcast
            now = now.AddSeconds(6);
            broadcast.SucceedOnSelect = true;
            var v3 = engine.EvaluateOnce();
            Assert.True(v3.BroadcastSynchronized);
            Assert.Equal("NV Broadcast Microphone (NVIDIA Broadcast)", v3.ActualMicrophone);
            Assert.Equal("Microphone (Example USB)", broadcast.SelectedSource);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void ApplicationRoutingRespectsSteamProtectionAndOwnershipRelease()
    {
        var devices = new List<Dictionary<string, string>>
        {
            FakeAudioAdapter.MakeDevice("{0.0.1.00000000}.{44444444-4444-4444-4444-444444444444}", "Processed Mic", "Example Virtual Bus", "Capture")
        };
        var rules = new List<ApplicationRoutingRule>
        {
            new() { Enabled = true, Name = "Steam blocked", Application = "steam.exe", Condition = "Devices available", Direction = "Capture", Device = "Processed Mic (Example Virtual Bus)", DuringSteam = true },
            new() { Enabled = true, Name = "VR app", Application = "ExampleVrApp.exe", Condition = "VD connected", Direction = "Capture", Device = "Processed Mic (Example Virtual Bus)", DuringSteam = true }
        };

        var results = new List<string>();
        var routes = ApplicationRouting.Plan(rules, devices, vd: true, steam: true, results);
        Assert.Equal("Steam owns this application", results[0]);
        Assert.Single(routes);
        Assert.Equal("ExampleVrApp.exe", routes[0].Application);

        // When VD disconnects, owned route should be released
        var results2 = new List<string>();
        var routes2 = ApplicationRouting.Plan(rules, devices, vd: false, steam: false, results2);
        Assert.DoesNotContain(routes2, r => r.Application == "ExampleVrApp.exe");
        Assert.True(ApplicationRouting.ShouldRelease(routes[0], routes2, rules, steam: false));
    }

    [Fact]
    public void DeviceIconClassifierRecognizesDeviceKinds()
    {
        Assert.Equal("earbuds", DeviceIconClassifier.Classify("Headphones", "Example Earbuds Stereo", "", false));
        Assert.Equal("earbuds-call", DeviceIconClassifier.Classify("Headset", "Example Earbuds Hands-Free", "", false));
        Assert.Equal("speakerphone", DeviceIconClassifier.Classify("Speakerphone", "Example USB Speakerphone", "", false));
        Assert.Equal("vr", DeviceIconClassifier.Classify("Speakers", "Virtual Desktop Audio", "", false));
        Assert.Equal("broadcast", DeviceIconClassifier.Classify("Microphone", "NVIDIA Broadcast", "", true));
        Assert.Equal("monitor", DeviceIconClassifier.Classify("Display", "NVIDIA High Definition Audio", "Monitor", false));
        Assert.Equal("digital", DeviceIconClassifier.Classify("Digital Output", "Realtek", "Digital", false));
        Assert.Equal("microphone", DeviceIconClassifier.Classify("Microphone", "Example", "DesktopMicrophone", true));
    }
}
