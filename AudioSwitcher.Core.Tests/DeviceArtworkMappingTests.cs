using System;
using System.Linq;
using AudioSwitcher.Presentation;
using FortyOne.AudioSwitcher;
using Xunit;

namespace AudioSwitcher.Core.Tests;

public sealed class DeviceArtworkMappingTests
{
    [Fact]
    public void ClassifierMapsGenericDeviceNamesToArtworkKinds()
    {
        Assert.Equal("earbuds", DeviceArtworkRenderer.Kind("Headphones", "Example earbuds Stereo", "", false));
        Assert.Equal("earbuds-call", DeviceArtworkRenderer.Kind("Headset", "Example earbuds Hands-Free", "", false));
        Assert.Equal("speakerphone", DeviceArtworkRenderer.Kind("Speakerphone", "Example Speakerphone", "", false));
        Assert.Equal("vr", DeviceArtworkRenderer.Kind("Speakers", "Virtual Desktop Audio", "", false));
        Assert.Equal("broadcast", DeviceArtworkRenderer.Kind("Microphone", "NVIDIA Broadcast", "", true));
        Assert.Equal("microphone", DeviceArtworkRenderer.Kind("Microphone", "Example", "DesktopMicrophone", true));
        Assert.Equal("speakers", DeviceArtworkRenderer.Kind("Speakers", "Example", "", false));
    }

    [Fact]
    public void OriginalArtworkRendersDistinctPngsAndReusesCache()
    {
        var stereo = DeviceArtworkRenderer.Png("earbuds", 32, false, "");
        var call = DeviceArtworkRenderer.Png("earbuds-call", 32, false, "");
        var again = DeviceArtworkRenderer.Png("earbuds", 32, false, "");
        Assert.True(stereo.Length > 8);
        Assert.Equal(new byte[] { 137, 80, 78, 71 }, stereo.Take(4).ToArray());
        Assert.False(stereo.SequenceEqual(call));
        Assert.True(stereo.SequenceEqual(again));
        Assert.Same(DeviceArtworkRenderer.Image("earbuds", 32, false, ""), DeviceArtworkRenderer.Image("earbuds", 32, false, ""));
    }

    [Fact]
    public void DeviceBadgesFollowLegacyOrder()
    {
        Assert.Equal("dfe", DeviceArtworkRenderer.Badges(true, true, false, true));
        Assert.Equal("c", DeviceArtworkRenderer.Badges(false, false, true, false));
        Assert.Equal("", DeviceArtworkRenderer.Badges(false, false, false, false));
    }

    [Fact]
    public void TrayUsesDefaultPlaybackArtworkOnlyWhenSettingEnabled()
    {
        Assert.Equal(TrayIconSelection.AppIconKey, TrayIconSelection.Key(false, "speakerphone"));
        Assert.Equal("device:speakerphone", TrayIconSelection.Key(true, "speakerphone"));
        Assert.Equal(TrayIconSelection.AppIconKey, TrayIconSelection.Key(true, null));
        Assert.True(TrayIconSelection.IsAppIcon(TrayIconSelection.Key(false, "vr")));
        Assert.Equal("vr", TrayIconSelection.DeviceKind(TrayIconSelection.Key(true, "vr")));
    }
}
