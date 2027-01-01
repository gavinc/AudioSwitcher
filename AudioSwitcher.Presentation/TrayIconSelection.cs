using System;

namespace AudioSwitcher.Presentation
{
    public static class TrayIconSelection
    {
        public const string AppIconKey = "app";

        public static string Key(bool showDefaultPlaybackDeviceIcon, string? defaultPlaybackKind)
        {
            if (!showDefaultPlaybackDeviceIcon || string.IsNullOrWhiteSpace(defaultPlaybackKind))
                return AppIconKey;
            return "device:" + defaultPlaybackKind.Trim();
        }

        public static bool IsAppIcon(string key) => string.Equals(key, AppIconKey, StringComparison.Ordinal);

        public static string? DeviceKind(string key)
        {
            if (string.IsNullOrEmpty(key) || !key.StartsWith("device:", StringComparison.Ordinal)) return null;
            return key.Substring("device:".Length);
        }
    }
}
