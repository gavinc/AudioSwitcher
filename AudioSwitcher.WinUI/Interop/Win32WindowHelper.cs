using System;
using System.IO;
using System.Runtime.InteropServices;

namespace AudioSwitcher.WinUI.Interop;

internal static class Win32WindowHelper
{
    private const int SwHide = 0;
    private const int SwRestore = 9;
    private const int SwShow = 5;
    private const uint WmSetIcon = 0x0080;
    private const int ImageIcon = 1;
    private const uint LrLoadFromFile = 0x0010;
    private const uint LrDefaultSize = 0x0040;
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaUseImmersiveDarkModeBefore20H1 = 19;

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadImage(IntPtr hInst, string name, uint type, int cx, int cy, uint fuLoad);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static void Hide(IntPtr hwnd) => ShowWindow(hwnd, SwHide);

    public static void ShowAndActivate(IntPtr hwnd)
    {
        ShowWindow(hwnd, SwRestore);
        ShowWindow(hwnd, SwShow);
        SetForegroundWindow(hwnd);
    }

    public static void SetIcon(IntPtr hwnd, string iconPath)
    {
        if (!File.Exists(iconPath)) return;
        var smallIcon = LoadImage(IntPtr.Zero, iconPath, ImageIcon, 16, 16, LrLoadFromFile);
        var bigIcon = LoadImage(IntPtr.Zero, iconPath, ImageIcon, 32, 32, LrLoadFromFile | LrDefaultSize);
        if (smallIcon != IntPtr.Zero) SendMessage(hwnd, WmSetIcon, IntPtr.Zero, smallIcon);
        if (bigIcon != IntPtr.Zero) SendMessage(hwnd, WmSetIcon, new IntPtr(1), bigIcon);
    }

    public static void SetDarkTitleBar(IntPtr hwnd, bool dark)
    {
        int value = dark ? 1 : 0;
        if (DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref value, sizeof(int)) != 0)
        {
            DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkModeBefore20H1, ref value, sizeof(int));
        }
    }
}
