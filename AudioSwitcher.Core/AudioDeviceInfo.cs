using System;

namespace FortyOne.AudioSwitcher
{
    public sealed class AudioDeviceInfo
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string AdapterName { get; set; } = "";
        public string Label { get; set; } = "";
        public string Direction { get; set; } = "Render"; // "Render" | "Capture"
        public string State { get; set; } = "Active";     // "Active" | "Disabled" | "Not Present" | "Unplugged"
        public bool IsDefault { get; set; }
        public bool IsDefaultMultimedia { get; set; }
        public bool IsDefaultCommunications { get; set; }
        public string IconKind { get; set; } = "speakers";
        public bool IsActive => string.Equals(State, "Active", StringComparison.OrdinalIgnoreCase);
        public bool IsCapture => string.Equals(Direction, "Capture", StringComparison.OrdinalIgnoreCase);
    }

    public static class DeviceIconClassifier
    {
        public static string Classify(string name, string adapter, string fallback, bool capture)
        {
            var text = ((name ?? "") + " " + (adapter ?? "")).ToLowerInvariant();
            if (text.Contains("speakerphone") || (text.Contains("jabra") && text.Contains("speak"))) return "speakerphone";
            if (text.Contains("pixel buds") || text.Contains("earbuds") || text.Contains("g fits") || text.Contains("g-fits"))
                return text.Contains("headset") || text.Contains("hands-free") ? "earbuds-call" : "earbuds";
            if (text.Contains("nvidia broadcast")) return "broadcast";
            if (text.Contains("voicemeeter")) return "mixer";
            if (text.Contains("virtual desktop") || text.Contains("bigscreen")) return "vr";
            if (text.Contains("steam streaming")) return "remote";
            if (text.Contains("cable")) return "cable";
            if (text.Contains("digital") || text.Contains("s/pdif")) return "digital";
            if (text.Contains("webcam") || text.Contains("usb2.0 mic") || text.Contains("splitcam")) return "webcam";
            if (text.Contains("droidcam")) return "phone";
            if (text.Contains("usb audio codec")) return "interface";
            if (text.Contains("headset")) return "headset";
            if (text.Contains("headphone")) return "headphones";
            if (text.Contains("high definition audio") && !text.Contains("realtek")) return "monitor";
            switch ((fallback ?? "").ToLowerInvariant())
            {
                case "headphones": return "headphones";
                case "headset": return "headset";
                case "monitor": return "monitor";
                case "phone": return "phone";
                case "digital": return "digital";
                case "stereomix": return "mixer";
                case "linein": return "cable";
                case "desktopmicrophone": return "microphone";
            }
            return capture ? "microphone" : "speakers";
        }
    }
}
