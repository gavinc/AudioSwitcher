using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FortyOne.AudioSwitcher;
using Xunit;

namespace AudioSwitcher.Core.Tests;

public sealed class ConfigStoreTests
{
    [Fact]
    public void RoutingSettingsRoundTripsLegacy202FormatWithoutDataLoss()
    {
        var dir = Path.Combine(Path.GetTempPath(), "as-cfg-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "Routing.json");
            // Exact v2.0.2 JavaScriptSerializer shape (no SchemaVersion field, escaped apostrophe)
            var legacyJson = "{\"Enabled\":true,\"PauseForSteam\":true,\"UseBroadcast\":true,\"KeepDefaultsOnRule\":true," +
                "\"Rules\":[{\"Enabled\":true,\"Name\":\"VR\",\"Condition\":\"VD connected\",\"ActivityApplication\":\"\",\"Playback\":\"Speakers (Virtual Desktop Audio)\",\"Microphone\":\"Microphone (Virtual Desktop Audio)\"}," +
                "{\"Enabled\":true,\"Name\":\"Call\",\"Condition\":\"Application microphone active\",\"ActivityApplication\":\"ChatApp.exe\",\"Playback\":\"Headset (Example\u0027s Buds Hands-Free)\",\"Microphone\":\"Headset (Example\u0027s Buds Hands-Free)\"}]," +
                "\"ApplicationRules\":[{\"Enabled\":true,\"Name\":\"Processed VR Mic\",\"Application\":\"VrApp.exe\",\"Condition\":\"VD connected\",\"Direction\":\"Capture\",\"Device\":\"Processed Mic (Example Bus)\",\"DuringSteam\":true,\"EnforceRepeatedly\":false}]}";
            File.WriteAllText(path, legacyJson);

            var load = ConfigStore.LoadRoutingSettings(path);
            Assert.True(load.LoadedFromPrimary);
            Assert.Null(load.Warning);
            Assert.True(load.Value.Enabled);
            Assert.Equal(2, load.Value.Rules.Count);
            Assert.Equal("Headset (Example's Buds Hands-Free)", load.Value.Rules[1].Playback);
            Assert.Single(load.Value.ApplicationRules);
            Assert.Equal("VrApp.exe", load.Value.ApplicationRules[0].Application);

            // Save creates .bak and round-trips cleanly
            ConfigStore.SaveRoutingSettings(path, load.Value);
            Assert.True(File.Exists(path + ".bak"));
            var reload = ConfigStore.LoadRoutingSettings(path);
            Assert.Equal(2, reload.Value.Rules.Count);
            Assert.Single(reload.Value.ApplicationRules);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void CorruptRoutingJsonPreservesOriginalAndRecoversFromBackup()
    {
        var dir = Path.Combine(Path.GetTempPath(), "as-corrupt-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "Routing.json");
            var good = new RoutingSettings
            {
                Enabled = true,
                Rules = new List<RoutingRule> { new() { Enabled = true, Name = "Desk", Condition = "Devices available", Playback = "Speakers (USB)", Microphone = "Mic (USB)" } }
            };
            ConfigStore.SaveRoutingSettings(path, good);
            ConfigStore.SaveRoutingSettings(path, good); // ensures .bak exists
            File.WriteAllText(path, "{ broken json !!!");

            var load = ConfigStore.LoadRoutingSettings(path);
            Assert.True(load.RecoveredFromBackup);
            Assert.NotNull(load.Warning);
            Assert.NotNull(load.CorruptBackupPath);
            Assert.True(File.Exists(load.CorruptBackupPath));
            Assert.Single(load.Value.Rules);
            Assert.Equal("Desk", load.Value.Rules[0].Name);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void CorruptRoutingJsonWithoutBackupPreservesFileAndDoesNotOverwrite()
    {
        var dir = Path.Combine(Path.GetTempPath(), "as-nobak-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "Routing.json");
            File.WriteAllText(path, "NOT VALID JSON");

            var load = ConfigStore.LoadRoutingSettings(path);
            Assert.False(load.RecoveredFromBackup);
            Assert.NotNull(load.Warning);
            Assert.True(File.Exists(load.CorruptBackupPath));
            Assert.Equal("NOT VALID JSON", File.ReadAllText(path)); // never silently overwritten
            Assert.False(load.Value.Enabled); // safe default
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void AppSettingsRoundTripsV202AudioSwitcherJsonFormat()
    {
        var dir = Path.Combine(Path.GetTempPath(), "as-app-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "AudioSwitcher.json");
            var legacy = "{\"CloseToTray\":\"True\",\"StartMinimized\":\"True\",\"AutoStartWithWindows\":\"True\",\"DualSwitchMode\":\"True\",\"PollForUpdates\":\"360\",\"HotKeys\":\"[]\",\"FavouriteDevices\":\"[]\"}";
            File.WriteAllText(path, legacy);

            var load = ConfigStore.LoadAppSettings(path);
            Assert.True(load.LoadedFromPrimary);
            Assert.True(load.Value.CloseToTray);
            Assert.True(load.Value.StartMinimized);
            Assert.True(load.Value.AutoStartWithWindows);
            Assert.True(load.Value.DualSwitchMode);
            Assert.Equal(360, load.Value.PollForUpdates);

            load.Value.Theme = "Dark";
            ConfigStore.SaveAppSettings(path, load.Value);
            var reload = ConfigStore.LoadAppSettings(path);
            Assert.Equal("Dark", reload.Value.Theme);
            Assert.True(reload.Value.DualSwitchMode);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void EngineStartupDoesNotUnsolicitedlyRewriteRoutingJson()
    {
        var dir = Path.Combine(Path.GetTempPath(), "as-nowrite-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "Routing.json");
            var original = "{\"Enabled\":false,\"Rules\":[]}";
            File.WriteAllText(path, original);
            var mtimeBefore = File.GetLastWriteTimeUtc(path);

            using var engine = new RoutingEngine(dir, new FakeAudioAdapter(), new FakeBroadcastAdapter(), new FakeSessionDetector());
            Assert.Equal(original, File.ReadAllText(path));
            Assert.Equal(mtimeBefore, File.GetLastWriteTimeUtc(path));
        }
        finally { Directory.Delete(dir, true); }
    }
}
