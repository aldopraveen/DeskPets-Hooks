using System.Runtime.InteropServices;

namespace DeskPet;

internal static partial class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo { public int Size; public Rect Bounds, Work; public uint Flags; }

    [DllImport("user32.dll")] public static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hgt, uint flags);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(Point p, uint flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr m, ref MonitorInfo info);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int cmd);

    [DllImport("user32.dll")] private static extern bool SetWindowDisplayAffinity(IntPtr h, uint affinity);

    /// <summary>Before this version, Windows would show a black box in the window's place instead of leaving it out.</summary>
    public static bool CanHideFromCapture { get; } = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041);

    /// <summary>Leaves a window out of screenshots, recordings and screen shares. It stays visible on the real screen.</summary>
    public static bool HideFromCapture(IntPtr hwnd, bool hide) =>
        CanHideFromCapture && SetWindowDisplayAffinity(hwnd, hide ? 0x11u /* EXCLUDEFROMCAPTURE */ : 0);

    /// <summary>Keeps the pet out of Alt+Tab and stops it from taking keyboard focus.</summary>
    public static void MakePassive(IntPtr hwnd) =>
        SetWindowLongPtr(hwnd, -20, GetWindowLongPtr(hwnd, -20) | 0x08000000 /* NOACTIVATE */ | 0x80 /* TOOLWINDOW */);

    /// <summary>Moves without resizing or activating, and puts the pet back above other topmost windows.</summary>
    public static void MoveTopmost(IntPtr hwnd, int x, int y) => SetWindowPos(hwnd, -1, x, y, 0, 0, 0x0001 | 0x0010);

    public static (Rect Bounds, Rect Work) MonitorAt(int x, int y)
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        GetMonitorInfo(MonitorFromPoint(new Point { X = x, Y = y }, 2 /* nearest */), ref info);
        return (info.Bounds, info.Work);
    }

    public static void BringForward(IntPtr hwnd)
    {
        if (IsIconic(hwnd)) ShowWindow(hwnd, 9 /* RESTORE */);
        SetForegroundWindow(hwnd);
    }
}
