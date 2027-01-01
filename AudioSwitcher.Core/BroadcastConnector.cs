using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace FortyOne.AudioSwitcher
{
    public interface IMicrophoneSourceAdapter
    {
        bool TrySelectSource(string sourceLabel);
        bool IsSourceSelected(string sourceLabel);
        string LastError { get; }
    }

    public sealed class BroadcastSourceAdapter : IMicrophoneSourceAdapter
    {
        public string LastError { get; private set; }

        public bool TrySelectSource(string sourceLabel)
        {
            try
            {
                string reason;
                var ok = BroadcastConnector.SelectMicrophone(sourceLabel, out reason);
                LastError = reason;
                return ok;
            }
            catch (TimeoutException error) { LastError = error.Message; return false; }
            catch (System.ComponentModel.Win32Exception error) { LastError = error.Message; return false; }
        }

        public bool IsSourceSelected(string sourceLabel)
        {
            try
            {
                string reason;
                var selected = BroadcastConnector.SelectedMicrophone(out reason);
                var ok = selected != null && BroadcastConnector.NormalizeLabel(selected) == BroadcastConnector.NormalizeLabel(sourceLabel);
                LastError = ok ? null : reason ?? "Broadcast still selects a different microphone";
                return ok;
            }
            catch (TimeoutException error) { LastError = error.Message; return false; }
            catch (System.ComponentModel.Win32Exception error) { LastError = error.Message; return false; }
        }

        public string ReadCurrentSource(out string reason)
        {
            try { return BroadcastConnector.SelectedMicrophone(out reason); }
            catch (TimeoutException error) { reason = error.Message; return null; }
            catch (System.ComponentModel.Win32Exception error) { reason = error.Message; return null; }
        }
    }

    // Retry policy only. Success is always established by actual source readback.
    public sealed class SourceSelectionRetry
    {
        private string lastSignature;
        private DateTime retryAfter;

        public bool NeedsAttempt(string signature, DateTime now)
        { return signature != lastSignature || now >= retryAfter; }

        public void Record(string signature, DateTime now, bool success)
        { lastSignature = signature; retryAfter = success ? DateTime.MinValue : now.AddSeconds(10); }

        public void Clear() { lastSignature = null; retryAfter = DateTime.MinValue; }
    }

    // NVIDIA Broadcast 1.4 native controls. Do not apply these IDs to other versions.
    public static class BroadcastConnector
    {
        private const int MicrophoneTabId = 1075;
        private const int MicrophoneSourceId = 1006;
        private const string DefaultBroadcastExe = @"C:\Program Files\NVIDIA Corporation\NVIDIA Broadcast\NVIDIA Broadcast UI.exe";

        private delegate bool EnumWindow(IntPtr window, IntPtr parameter);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string className, string title);
        [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumWindow callback, IntPtr parameter);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder name, int length);
        [DllImport("user32.dll")] private static extern int GetDlgCtrlID(IntPtr window);
        [DllImport("user32.dll")] private static extern IntPtr GetParent(IntPtr window);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessageTimeout(IntPtr window, uint message, IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessageTimeout(IntPtr window, uint message, IntPtr wParam, StringBuilder lParam, uint flags, uint timeout, out IntPtr result);

        public static bool IsSupportedVersionInstalled(out string detectedVersion, out string reason)
        {
            detectedVersion = null;
            reason = null;
            if (!File.Exists(DefaultBroadcastExe))
            {
                reason = "NVIDIA Broadcast is not installed";
                return false;
            }
            var version = FileVersionInfo.GetVersionInfo(DefaultBroadcastExe).FileVersion ?? "";
            detectedVersion = version;
            if (!version.StartsWith("1.4.", StringComparison.Ordinal))
            {
                reason = "Source synchronization supports Broadcast 1.4 only";
                return false;
            }
            return true;
        }

        private static IntPtr Message(IntPtr window, uint message, IntPtr wParam, IntPtr lParam)
        {
            IntPtr result;
            if (SendMessageTimeout(window, message, wParam, lParam, 2, 1000, out result) == IntPtr.Zero)
                throw new TimeoutException("NVIDIA Broadcast did not respond");
            return result;
        }

        private static List<IntPtr> Controls(IntPtr parent, string className, int id)
        {
            var controls = new List<IntPtr>();
            EnumChildWindows(parent, (window, parameter) =>
            {
                var name = new StringBuilder(256);
                GetClassName(window, name, name.Capacity);
                if (name.ToString() == className && GetDlgCtrlID(window) == id) controls.Add(window);
                return true;
            }, IntPtr.Zero);
            return controls;
        }

        private static IntPtr MicrophoneControl(bool allowTabActivation, out string reason)
        {
            reason = null;
            if (!File.Exists(DefaultBroadcastExe) || !(FileVersionInfo.GetVersionInfo(DefaultBroadcastExe).FileVersion ?? "").StartsWith("1.4.", StringComparison.Ordinal))
            {
                reason = "Source synchronization supports Broadcast 1.4 only";
                return IntPtr.Zero;
            }
            var parent = FindWindow("RTXVoiceWindowClass", null);
            if (parent == IntPtr.Zero)
            {
                reason = "Broadcast microphone window is not ready";
                return IntPtr.Zero;
            }
            var sources = Controls(parent, "ComboBox", MicrophoneSourceId);
            if (sources.Count == 0 && allowTabActivation)
            {
                var tabs = Controls(parent, "Button", MicrophoneTabId);
                if (tabs.Count == 1)
                {
                    Message(tabs[0], 0xF5, IntPtr.Zero, IntPtr.Zero);
                    Thread.Sleep(200);
                    sources = Controls(parent, "ComboBox", MicrophoneSourceId);
                }
            }
            if (sources.Count != 1)
            {
                reason = "Broadcast microphone source control is missing or ambiguous";
                return IntPtr.Zero;
            }
            return sources[0];
        }

        private static string Label(IntPtr combo, int index)
        {
            var length = Message(combo, 0x149, new IntPtr(index), IntPtr.Zero).ToInt32();
            if (length < 0 || length > 4096) return null;
            var value = new StringBuilder(length + 1);
            IntPtr result;
            if (SendMessageTimeout(combo, 0x148, new IntPtr(index), value, 2, 1000, out result) == IntPtr.Zero)
                throw new TimeoutException("NVIDIA Broadcast source list did not respond");
            return result.ToInt64() < 0 ? null : value.ToString();
        }

        public static string NormalizeLabel(string value)
        { return Regex.Replace(Regex.Replace(value ?? "", @"(^|\()\d+\s*-\s*", "$1"), @"\s+", " ").Trim().ToUpperInvariant(); }

        public static int UniqueSourceIndex(string[] labels, string wanted)
        {
            var matches = (labels ?? Array.Empty<string>())
                .Select((label, index) => new { label, index })
                .Where(item => NormalizeLabel(item.label) == NormalizeLabel(wanted))
                .ToArray();
            return !string.IsNullOrWhiteSpace(wanted) && matches.Length == 1 ? matches[0].index : -1;
        }

        public static string SelectedMicrophone(out string reason)
        {
            var combo = MicrophoneControl(false, out reason);
            if (combo == IntPtr.Zero) return null;
            var selected = Message(combo, 0x147, IntPtr.Zero, IntPtr.Zero).ToInt32();
            if (selected < 0)
            {
                reason = "Broadcast has no microphone selected";
                return null;
            }
            return Label(combo, selected);
        }

        public static bool SelectMicrophone(string sourceLabel, out string reason)
        {
            var combo = MicrophoneControl(true, out reason);
            if (combo == IntPtr.Zero) return false;
            var count = Message(combo, 0x146, IntPtr.Zero, IntPtr.Zero).ToInt32();
            if (count < 1 || count > 1024)
            {
                reason = "Broadcast microphone list is not ready";
                return false;
            }
            var labels = Enumerable.Range(0, count).Select(index => Label(combo, index)).ToArray();
            var target = UniqueSourceIndex(labels, sourceLabel);
            if (target < 0)
            {
                reason = "No unique Broadcast microphone matches the selected source";
                return false;
            }
            if (Message(combo, 0x147, IntPtr.Zero, IntPtr.Zero).ToInt32() != target)
            {
                Message(combo, 0x14E, new IntPtr(target), IntPtr.Zero);
                Message(GetParent(combo), 0x111, new IntPtr((1 << 16) | MicrophoneSourceId), combo);
            }
            var actual = Message(combo, 0x147, IntPtr.Zero, IntPtr.Zero).ToInt32();
            var ok = actual == target && NormalizeLabel(Label(combo, actual)) == NormalizeLabel(sourceLabel);
            reason = ok ? null : "Broadcast did not retain the selected microphone";
            return ok;
        }
    }
}
