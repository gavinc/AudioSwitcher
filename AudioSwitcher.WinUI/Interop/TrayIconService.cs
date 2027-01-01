using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using AudioSwitcher.Presentation;
using FortyOne.AudioSwitcher;

namespace AudioSwitcher.WinUI.Interop;

internal sealed class TrayIconService : IDisposable
{
    private const uint WmApp = 0x8000;
    private const uint WmTrayIcon = WmApp + 1;
    private const uint WmShowRoutingEditor = 0x8011;
    private const uint WmHotKey = 0x0312;
    private const uint WmLButtonUp = 0x0202;
    private const uint WmLButtonDblClk = 0x0203;
    private const uint WmRButtonUp = 0x0205;
    private const uint NimAdd = 0x00000000;
    private const uint NimModify = 0x00000001;
    private const uint NimDelete = 0x00000002;
    private const uint NifMessage = 0x00000001;
    private const uint NifIcon = 0x00000002;
    private const uint NifTip = 0x00000004;
    private const uint ImageIcon = 1;
    private const uint LrLoadFromFile = 0x0010;
    private const uint MfString = 0x0000;
    private const uint MfSeparator = 0x0800;
    private const uint MfChecked = 0x0008;
    private const uint MfPopup = 0x0010;
    private const uint TpmReturnCmd = 0x0100;
    private const uint TpmRightButton = 0x0002;

    private const uint CmdOpen = 1001;
    private const uint CmdToggleRouting = 1002;
    private const uint CmdCheckUpdates = 1003;
    private const uint CmdExit = 1004;
    private const uint CmdDeviceBase = 2000;

    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WndClassEx
    {
        public uint cbSize;
        public uint style;
        public WndProcDelegate lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X; public int Y; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClassEx(ref WndClassEx lpwcx);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowEx(uint dwExStyle, string lpClassName, string lpWindowName, uint dwStyle,
        int x, int y, int nWidth, int nHeight, IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string lpString);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIcon(uint dwMessage, ref NotifyIconData lpData);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadImage(IntPtr hInst, string name, uint type, int cx, int cy, uint fuLoad);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenu(IntPtr hMenu, uint uFlags, UIntPtr uIDNewItem, string? lpNewItem);

    [DllImport("user32.dll")]
    private static extern uint TrackPopupMenuEx(IntPtr hMenu, uint uFlags, int x, int y, IntPtr hwnd, IntPtr lptpm);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr hMenu);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point lpPoint);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private readonly MainViewModel viewModel;
    private readonly Action onShowWindow;
    private readonly Action onExit;
    private readonly WndProcDelegate wndProc;
    private readonly uint taskbarCreatedMsg;
    private readonly IntPtr hIcon;
    private IntPtr deviceIcon;
    private IntPtr shownIcon;
    private string shownKey = TrayIconSelection.AppIconKey;
    private string tooltip = "AudioSwitcher";
    private readonly IntPtr messageHwnd;
    private readonly List<int> registeredHotKeys = new();
    private bool disposed;

    public TrayIconService(MainViewModel viewModel, string iconPath, Action onShowWindow, Action onExit)
    {
        this.viewModel = viewModel;
        this.onShowWindow = onShowWindow;
        this.onExit = onExit;
        wndProc = WndProc;
        taskbarCreatedMsg = RegisterWindowMessage("TaskbarCreated");

        var className = "AudioSwitcherTrayHost_" + Guid.NewGuid().ToString("N");
        var wc = new WndClassEx
        {
            cbSize = (uint)Marshal.SizeOf<WndClassEx>(),
            lpfnWndProc = wndProc,
            lpszClassName = className
        };
        RegisterClassEx(ref wc);
        messageHwnd = CreateWindowEx(0, className, "AudioSwitcherTrayHost", 0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);

        hIcon = File.Exists(iconPath)
            ? LoadImage(IntPtr.Zero, iconPath, ImageIcon, 16, 16, LrLoadFromFile)
            : IntPtr.Zero;

        shownIcon = hIcon;
        AddOrUpdateIcon("AudioSwitcher");
        RefreshDeviceIcon();
        RefreshHotKeys();
    }

    public void RefreshDeviceIcon()
    {
        if (disposed || messageHwnd == IntPtr.Zero) return;
        var playback = viewModel.Devices.PlaybackDevices.FirstOrDefault(d => d.IsDefault);
        var key = TrayIconSelection.Key(viewModel.AppSettings.ShowDPDeviceIconInTray, playback?.IconKind);
        if (string.Equals(key, shownKey, StringComparison.Ordinal)) return;

        var next = hIcon;
        IntPtr created = IntPtr.Zero;
        var kind = TrayIconSelection.DeviceKind(key);
        if (kind != null)
        {
            try
            {
                var bitmap = DeviceArtworkRenderer.Image(kind, 32, false);
                created = bitmap.GetHicon();
                next = created;
            }
            catch
            {
                key = TrayIconSelection.AppIconKey;
                next = hIcon;
            }
        }

        shownKey = key;
        shownIcon = next;
        AddOrUpdateIcon(tooltip, modify: true);
        if (deviceIcon != IntPtr.Zero && deviceIcon != next)
        {
            DestroyIcon(deviceIcon);
            deviceIcon = IntPtr.Zero;
        }
        if (created != IntPtr.Zero) deviceIcon = created;
    }

    public void UpdateTooltip(string tip)
    {
        if (disposed || messageHwnd == IntPtr.Zero) return;
        tooltip = tip;
        AddOrUpdateIcon(tip, modify: true);
        RefreshDeviceIcon();
    }

    public void RefreshHotKeys()
    {
        if (disposed || messageHwnd == IntPtr.Zero) return;
        foreach (var id in registeredHotKeys) UnregisterHotKey(messageHwnd, id);
        registeredHotKeys.Clear();

        if (viewModel.AppSettings.DisableHotKeys) return;
        var entries = viewModel.AppSettings.GetHotKeys();
        for (int i = 0; i < entries.Count; i++)
        {
            int id = 100 + i;
            if (RegisterHotKey(messageHwnd, id, (uint)entries[i].Modifiers, (uint)entries[i].Key))
                registeredHotKeys.Add(id);
        }
    }

    private void AddOrUpdateIcon(string tooltip, bool modify = false)
    {
        var tip = string.IsNullOrWhiteSpace(tooltip) ? "AudioSwitcher" : tooltip;
        if (tip.Length > 127) tip = tip.Substring(0, 127);

        var data = new NotifyIconData
        {
            cbSize = (uint)Marshal.SizeOf<NotifyIconData>(),
            hWnd = messageHwnd,
            uID = 1,
            uFlags = NifMessage | NifIcon | NifTip,
            uCallbackMessage = WmTrayIcon,
            hIcon = shownIcon == IntPtr.Zero ? hIcon : shownIcon,
            szTip = tip
        };
        Shell_NotifyIcon(modify ? NimModify : NimAdd, ref data);
    }

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == taskbarCreatedMsg && taskbarCreatedMsg != 0)
        {
            AddOrUpdateIcon(tooltip);
            return IntPtr.Zero;
        }
        if (msg == WmShowRoutingEditor)
        {
            onShowWindow();
            return IntPtr.Zero;
        }
        if (msg == WmHotKey)
        {
            HandleHotKey((int)wParam - 100);
            return IntPtr.Zero;
        }
        if (msg == WmTrayIcon)
        {
            var evt = (uint)(lParam.ToInt64() & 0xFFFF);
            if (evt == WmLButtonDblClk || (evt == WmLButtonUp && !viewModel.AppSettings.EnableQuickSwitch))
            {
                onShowWindow();
            }
            else if (evt == WmRButtonUp || (evt == WmLButtonUp && viewModel.AppSettings.EnableQuickSwitch))
            {
                ShowContextMenu();
            }
            return IntPtr.Zero;
        }
        return DefWindowProc(hWnd, msg, wParam, lParam);
    }

    private void HandleHotKey(int index)
    {
        var entries = viewModel.AppSettings.GetHotKeys();
        if (index < 0 || index >= entries.Count) return;
        var targetGuid = entries[index].DeviceId;
        var dev = viewModel.Devices.PlaybackDevices.Concat(viewModel.Devices.RecordingDevices)
            .FirstOrDefault(d => d.EndpointGuid == targetGuid && d.IsActive);
        if (dev != null) viewModel.Devices.SetDefaultCommand.Execute(dev);
    }

    private void ShowContextMenu()
    {
        var menu = CreatePopupMenu();
        var playbackMenu = CreatePopupMenu();
        var recordingMenu = CreatePopupMenu();
        var deviceCommands = new Dictionary<uint, DeviceItemViewModel>();
        uint nextId = CmdDeviceBase;

        var playList = viewModel.Devices.PlaybackDevices.Where(d => d.IsActive).ToList();
        var favPlay = playList.Where(d => d.IsFavourite).ToList();
        foreach (var d in (favPlay.Count > 0 ? favPlay : playList))
        {
            var id = nextId++;
            deviceCommands[id] = d;
            AppendMenu(playbackMenu, MfString | (d.IsDefault ? MfChecked : 0), new UIntPtr(id), d.Label);
        }

        var recList = viewModel.Devices.RecordingDevices.Where(d => d.IsActive).ToList();
        var favRec = recList.Where(d => d.IsFavourite).ToList();
        foreach (var d in (favRec.Count > 0 ? favRec : recList))
        {
            var id = nextId++;
            deviceCommands[id] = d;
            AppendMenu(recordingMenu, MfString | (d.IsDefault ? MfChecked : 0), new UIntPtr(id), d.Label);
        }

        AppendMenu(menu, MfString, new UIntPtr(CmdOpen), "Open AudioSwitcher");
        AppendMenu(menu, MfSeparator, UIntPtr.Zero, null);
        AppendMenu(menu, MfPopup, new UIntPtr((ulong)playbackMenu.ToInt64()), "Playback devices");
        AppendMenu(menu, MfPopup, new UIntPtr((ulong)recordingMenu.ToInt64()), "Recording devices");
        AppendMenu(menu, MfSeparator, UIntPtr.Zero, null);
        AppendMenu(menu, MfString | (viewModel.Overview.AutomaticRoutingEnabled ? MfChecked : 0), new UIntPtr(CmdToggleRouting), "Automatic routing");
        AppendMenu(menu, MfString, new UIntPtr(CmdCheckUpdates), "Check for updates");
        AppendMenu(menu, MfSeparator, UIntPtr.Zero, null);
        AppendMenu(menu, MfString, new UIntPtr(CmdExit), "Exit");

        GetCursorPos(out var pt);
        SetForegroundWindow(messageHwnd);
        var selected = TrackPopupMenuEx(menu, TpmReturnCmd | TpmRightButton, pt.X, pt.Y, messageHwnd, IntPtr.Zero);

        DestroyMenu(playbackMenu);
        DestroyMenu(recordingMenu);
        DestroyMenu(menu);

        if (selected == CmdOpen) onShowWindow();
        else if (selected == CmdToggleRouting) viewModel.Overview.AutomaticRoutingEnabled = !viewModel.Overview.AutomaticRoutingEnabled;
        else if (selected == CmdCheckUpdates) _ = viewModel.Settings.CheckForUpdatesAsync();
        else if (selected == CmdExit) onExit();
        else if (deviceCommands.TryGetValue(selected, out var dev)) viewModel.Devices.SetDefaultCommand.Execute(dev);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (messageHwnd != IntPtr.Zero)
        {
            foreach (var id in registeredHotKeys) UnregisterHotKey(messageHwnd, id);
            registeredHotKeys.Clear();
            var data = new NotifyIconData { cbSize = (uint)Marshal.SizeOf<NotifyIconData>(), hWnd = messageHwnd, uID = 1 };
            Shell_NotifyIcon(NimDelete, ref data);
            DestroyWindow(messageHwnd);
        }
        if (deviceIcon != IntPtr.Zero) { DestroyIcon(deviceIcon); deviceIcon = IntPtr.Zero; }
        if (hIcon != IntPtr.Zero) DestroyIcon(hIcon);
    }
}
