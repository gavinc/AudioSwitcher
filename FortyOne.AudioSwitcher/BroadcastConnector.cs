using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Text.RegularExpressions;

namespace FortyOne.AudioSwitcher
{
    // Ported from the user's AutoHotkey SetBroadcastMicSource/SelectComboItemContains.
    internal static class BroadcastConnector
    {
        private delegate bool EnumWindow(IntPtr window, IntPtr parameter);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string className, string title);
        [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumWindow callback, IntPtr parameter);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder name, int length);
        [DllImport("user32.dll")] private static extern int GetDlgCtrlID(IntPtr window);
        [DllImport("user32.dll")] private static extern IntPtr GetParent(IntPtr window);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessageTimeout(IntPtr window, uint message, IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessageTimeout(IntPtr window, uint message, IntPtr wParam, StringBuilder lParam, uint flags, uint timeout, out IntPtr result);

        private static IntPtr Message(IntPtr window, uint message, IntPtr wParam, IntPtr lParam)
        {
            IntPtr result;
            if (SendMessageTimeout(window, message, wParam, lParam, 2, 1000, out result) == IntPtr.Zero)
                throw new TimeoutException("NVIDIA Broadcast did not respond.");
            return result;
        }

        private static List<IntPtr> Controls(IntPtr parent, string className)
        {
            var controls = new List<IntPtr>();
            EnumChildWindows(parent, (window, parameter) => {
                var name = new StringBuilder(256);
                GetClassName(window, name, name.Capacity);
                if (name.ToString() == className) controls.Add(window);
                return true;
            }, IntPtr.Zero);
            return controls;
        }

        public static bool SelectMicrophone(string contains)
        {
            var exe = @"C:\Program Files\NVIDIA Corporation\NVIDIA Broadcast\NVIDIA Broadcast UI.exe";
            if (!System.IO.File.Exists(exe) || !FileVersionInfo.GetVersionInfo(exe).FileVersion.StartsWith("1.4.")) return false;
            var parent = FindWindow("RTXVoiceWindowClass", null);
            if (parent == IntPtr.Zero) return false;
            var buttons = Controls(parent, "Button");
            if (buttons.Count < 4) return false;
            Message(buttons[3], 0xF5, IntPtr.Zero, IntPtr.Zero); // BM_CLICK, Microphone tab
            Thread.Sleep(250);
            var combos = Controls(parent, "ComboBox");
            if (combos.Count < 6) return false;
            var combo = combos[5];
            var count = Message(combo, 0x146, IntPtr.Zero, IntPtr.Zero).ToInt32();
            var selected = Message(combo, 0x147, IntPtr.Zero, IntPtr.Zero).ToInt32();
            for (var index = 0; index < count; index++)
            {
                var length = Message(combo, 0x149, new IntPtr(index), IntPtr.Zero).ToInt32();
                if (length < 0 || length > 4096) continue;
                var text = new StringBuilder(length + 1);
                IntPtr result;
                if (SendMessageTimeout(combo, 0x148, new IntPtr(index), text, 2, 1000, out result) == IntPtr.Zero) return false;
                var label = Regex.Replace(text.ToString(), @"(^|\()\d+\s*-\s*", "$1");
                if (!label.Equals(contains, StringComparison.OrdinalIgnoreCase)) continue;
                if (selected != index)
                {
                    Message(combo, 0x14E, new IntPtr(index), IntPtr.Zero); // CB_SETCURSEL
                    Message(GetParent(combo), 0x111, new IntPtr((1 << 16) | GetDlgCtrlID(combo)), combo); // CBN_SELCHANGE
                }
                return Message(combo, 0x147, IntPtr.Zero, IntPtr.Zero).ToInt32() == index;
            }
            return false;
        }
    }

    internal static class Mixer
    {
        private const string Dll = @"C:\Program Files (x86)\VB\Voicemeeter\VoicemeeterRemote64.dll";
        [DllImport(Dll)] private static extern int VBVMR_Login();
        [DllImport(Dll)] private static extern int VBVMR_IsParametersDirty();
        [DllImport(Dll, CharSet = CharSet.Ansi)] private static extern int VBVMR_SetParameterStringA(string name, string value);
        private static bool loggedIn;

        public static void Load(string profile)
        {
            if (!loggedIn)
            {
                if (VBVMR_Login() < 0) throw new InvalidOperationException("Could not connect to Voicemeeter.");
                loggedIn = true;
            }
            VBVMR_IsParametersDirty();
            if (VBVMR_SetParameterStringA("Command.Load", profile) != 0) throw new InvalidOperationException("Could not load the amplified microphone profile.");
            Thread.Sleep(1000);
            VBVMR_IsParametersDirty();
        }
    }
}
