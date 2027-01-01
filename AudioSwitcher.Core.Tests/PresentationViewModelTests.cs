using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AudioSwitcher.Presentation;
using FortyOne.AudioSwitcher;
using Xunit;

namespace AudioSwitcher.Core.Tests;

public sealed class PresentationViewModelTests
{
    [Fact]
    public void IncrementalUpdatesPreserveItemInstancesWithoutRebuildingCollections()
    {
        var dir = Path.Combine(Path.GetTempPath(), "as-vm-" + Guid.NewGuid().ToString("N"));
        try
        {
            var audio = new FakeAudioAdapter();
            audio.Devices.Add(FakeAudioAdapter.MakeDevice("{0.0.0.00000000}.{11111111-1111-1111-1111-111111111111}", "Speakers", "Example Desk", "Render", "Active", isDefault: true));
            audio.Devices.Add(FakeAudioAdapter.MakeDevice("{0.0.0.00000000}.{22222222-2222-2222-2222-222222222222}", "Headphones", "Example Buds Stereo", "Render", "Active"));
            audio.Devices.Add(FakeAudioAdapter.MakeDevice("{0.0.1.00000000}.{33333333-3333-3333-3333-333333333333}", "Speakerphone", "Example Desk", "Capture", "Active", isDefault: true));

            var broadcast = new FakeBroadcastAdapter();
            var detector = new FakeSessionDetector();

            using var vm = new MainViewModel(
                dir,
                new ImmediateDispatcher(),
                audio,
                broadcast,
                detector,
                new FakeUpdateService(),
                startBackgroundRouting: false);

            vm.GeneralRouting.AddRuleCommand.Execute(null);
            vm.GeneralRouting.Rules[0].Name = "Everyday Stereo";
            vm.GeneralRouting.Rules[0].Playback = "Headphones (Example Buds Stereo)";
            vm.GeneralRouting.Rules[0].Microphone = "Speakerphone (Example Desk)";
            vm.GeneralRouting.AutomaticRoutingEnabled = true;
            vm.GeneralRouting.Save();

            vm.EvaluateNowSync();

            var firstRuleRef = vm.GeneralRouting.Rules[0];
            var firstDeviceRef = vm.Devices.PlaybackDevices.First(d => d.Id.Contains("22222222"));
            Assert.Equal("Headphones (Example Buds Stereo)", vm.Overview.DesiredPlayback);
            Assert.Equal("Headphones (Example Buds Stereo)", vm.Overview.ActualPlayback);

            // Second poll must update in-place without recreating rule or device ViewModel instances
            vm.EvaluateNowSync();
            Assert.Same(firstRuleRef, vm.GeneralRouting.Rules[0]);
            Assert.Same(firstDeviceRef, vm.Devices.PlaybackDevices.First(d => d.Id.Contains("22222222")));
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void OverviewDistinguishesYieldingAndBroadcastFailure()
    {
        var dir = Path.Combine(Path.GetTempPath(), "as-ov-" + Guid.NewGuid().ToString("N"));
        try
        {
            var audio = new FakeAudioAdapter();
            audio.Devices.Add(FakeAudioAdapter.MakeDevice("{0.0.0.00000000}.{11111111-1111-1111-1111-111111111111}", "Speakers", "Example Desk", "Render", "Active", isDefault: true));
            audio.Devices.Add(FakeAudioAdapter.MakeDevice("{0.0.1.00000000}.{22222222-2222-2222-2222-222222222222}", "Microphone", "Example Desk", "Capture", "Active", isDefault: true));
            audio.Devices.Add(FakeAudioAdapter.MakeDevice("{0.0.1.00000000}.{33333333-3333-3333-3333-333333333333}", "NV Broadcast Microphone", "NVIDIA Broadcast", "Capture", "Active"));

            var broadcast = new FakeBroadcastAdapter { SucceedOnSelect = false };
            var detector = new FakeSessionDetector { SteamStreaming = true };

            using var vm = new MainViewModel(dir, new ImmediateDispatcher(), audio, broadcast, detector, new FakeUpdateService(), startBackgroundRouting: false);
            vm.Engine.SaveSettings(new RoutingSettings
            {
                Enabled = true,
                PauseForSteam = true,
                UseBroadcast = true,
                Rules = new List<RoutingRule> { new() { Enabled = true, Name = "Base", Condition = "Devices available", Playback = "Speakers (Example Desk)", Microphone = "Microphone (Example Desk)" } }
            });
            vm.GeneralRouting.LoadFromModel(vm.Engine.GetSettingsSnapshot());

            // 1. Steam streaming -> yielding clearly reported
            vm.EvaluateNowSync();
            Assert.True(vm.Overview.IsYieldingToSteam);
            Assert.Contains("Steam Remote Play", vm.Overview.Summary);

            // 2. Steam stops, Broadcast fails -> direct fallback & failure surfaced honestly
            detector.SteamStreaming = false;
            vm.EvaluateNowSync();
            Assert.False(vm.Overview.IsYieldingToSteam);
            Assert.True(vm.Overview.HasFailure);
            Assert.False(vm.Overview.BroadcastSynchronized);
            Assert.Equal("Microphone (Example Desk)", vm.Overview.ActualMicrophone);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void RulesReorderSaveAndPersistAcrossRestart()
    {
        var dir = Path.Combine(Path.GetTempPath(), "as-reorder-" + Guid.NewGuid().ToString("N"));
        try
        {
            using (var vm = new MainViewModel(dir, new ImmediateDispatcher(), new FakeAudioAdapter(), new FakeBroadcastAdapter(), new FakeSessionDetector(), new FakeUpdateService(), startBackgroundRouting: false))
            {
                vm.GeneralRouting.AddRuleCommand.Execute(null);
                vm.GeneralRouting.Rules[0].Condition = "VD connected";
                vm.GeneralRouting.Rules[0].Name = "First";
                vm.GeneralRouting.AddRuleCommand.Execute(null);
                vm.GeneralRouting.Rules[1].Condition = "VD connected";
                vm.GeneralRouting.Rules[1].Name = "Second";

                vm.GeneralRouting.SelectedRule = vm.GeneralRouting.Rules[1];
                vm.GeneralRouting.MoveRuleUpCommand.Execute(null);
                Assert.Equal("Second", vm.GeneralRouting.Rules[0].Name);
                Assert.Equal(1, vm.GeneralRouting.Rules[0].PriorityNumber);
                Assert.Equal("First", vm.GeneralRouting.Rules[1].Name);
                Assert.Equal(2, vm.GeneralRouting.Rules[1].PriorityNumber);

                vm.GeneralRouting.Save();
            }

            // Reopen from disk
            using (var vm2 = new MainViewModel(dir, new ImmediateDispatcher(), new FakeAudioAdapter(), new FakeBroadcastAdapter(), new FakeSessionDetector(), new FakeUpdateService(), startBackgroundRouting: false))
            {
                Assert.Equal(2, vm2.GeneralRouting.Rules.Count);
                Assert.Equal("Second", vm2.GeneralRouting.Rules[0].Name);
                Assert.Equal("First", vm2.GeneralRouting.Rules[1].Name);
            }
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void StandardPairMapsToFallbackDevicesAvailableRuleWithoutSchemaBreak()
    {
        var dir = Path.Combine(Path.GetTempPath(), "as-std-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var vm = new MainViewModel(dir, new ImmediateDispatcher(), new FakeAudioAdapter(), new FakeBroadcastAdapter(), new FakeSessionDetector(), new FakeUpdateService(), startBackgroundRouting: false);
            vm.GeneralRouting.StandardPairPlayback = "Speakers (Example USB)";
            vm.GeneralRouting.StandardPairMicrophone = "Microphone (Example USB)";
            vm.GeneralRouting.AddRuleCommand.Execute(null);
            vm.GeneralRouting.Rules[0].Name = "VR override";
            vm.GeneralRouting.Rules[0].Condition = "VD connected";
            vm.GeneralRouting.Save();

            Assert.Equal(2, vm.GeneralRouting.Rules.Count);
            Assert.False(vm.GeneralRouting.Rules[0].IsStandardPair);
            Assert.True(vm.GeneralRouting.Rules[1].IsStandardPair);
            Assert.Equal("Standard pair", vm.GeneralRouting.Rules[1].RoleLabel);
            Assert.Equal("Speakers (Example USB)", vm.GeneralRouting.Rules[1].Playback);
            Assert.Equal("Microphone (Example USB)", vm.GeneralRouting.Rules[1].Microphone);
            Assert.Equal("Devices available", vm.GeneralRouting.Rules[1].Condition);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void StandardPairUsesLastDevicesAvailableRuleAndOpenDoesNotRewriteFile()
    {
        var dir = Path.Combine(Path.GetTempPath(), "as-std-last-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "Routing.json");
            var json = "{\"SchemaVersion\":1,\"Enabled\":true,\"PauseForSteam\":true,\"UseBroadcast\":false,\"KeepDefaultsOnRule\":true,\"Rules\":[" +
                "{\"Enabled\":true,\"Name\":\"VR override\",\"Condition\":\"VD connected\",\"ActivityApplication\":\"\",\"Playback\":\"Speakers (Example VR)\",\"Microphone\":\"Microphone (Example VR)\"}," +
                "{\"Enabled\":true,\"Name\":\"Preferred when available\",\"Condition\":\"Devices available\",\"ActivityApplication\":\"\",\"Playback\":\"Headphones (Example Wireless)\",\"Microphone\":\"Microphone (Example Desk)\"}," +
                "{\"Enabled\":true,\"Name\":\"Desk fallback\",\"Condition\":\"Devices available\",\"ActivityApplication\":\"\",\"Playback\":\"Speakers (Example Desk)\",\"Microphone\":\"Microphone (Example Desk)\"}]," +
                "\"ApplicationRules\":[]}";
            File.WriteAllText(path, json);
            var before = File.ReadAllBytes(path);

            using (var vm = new MainViewModel(dir, new ImmediateDispatcher(), new FakeAudioAdapter(), new FakeBroadcastAdapter(), new FakeSessionDetector(), new FakeUpdateService(), startBackgroundRouting: false))
            {
                Assert.Equal("Speakers (Example Desk)", vm.GeneralRouting.StandardPairPlayback);
                Assert.Equal("Microphone (Example Desk)", vm.GeneralRouting.StandardPairMicrophone);
                Assert.False(vm.GeneralRouting.Rules[1].IsStandardPair);
                Assert.True(vm.GeneralRouting.Rules[2].IsStandardPair);
                Assert.Equal("Override #2", vm.GeneralRouting.Rules[1].RoleLabel);
                Assert.Equal("Standard pair", vm.GeneralRouting.Rules[2].RoleLabel);
                Assert.False(vm.GeneralRouting.HasUnsavedChanges);
            }

            Assert.Equal(before, File.ReadAllBytes(path));
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
}