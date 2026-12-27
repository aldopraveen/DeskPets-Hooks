using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace PetCore;

/// <summary>The desktop app a hook came from, such as VS Code, Claude or a terminal.</summary>
/// <param name="Window">The exact window when it is known (terminals), otherwise 0.</param>
public sealed record AppOrigin(int Pid, long Window, string Name)
{
    /// <summary>
    /// Climbs from this process to the first parent that owns a visible window. Has to run inside the hook, while
    /// those parents are still alive.
    /// </summary>
    /// <param name="mayDetach">Lets the search borrow a parent's console to find its terminal window. The caller loses its own console.</param>
    public static AppOrigin? Find(bool mayDetach)
    {
        // A command typed into a terminal shares that terminal's console.
        if (FromConsole() is { } own) return own;

        foreach (var (pid, name) in Parents())
        {
            if (name.Equals("explorer", StringComparison.OrdinalIgnoreCase)) return null; // the desktop itself
            if (mayDetach)
            {
                // Terminals started through Windows' default-terminal setting aren't parents of their shells,
                // but the shell's console still knows which window it is shown in.
                FreeConsole();
                if (AttachConsole((uint)pid) && FromConsole() is { } terminal) return terminal;
            }
            if (Desktop.WindowsOf([pid]).Count > 0) return new AppOrigin(pid, 0, name);
        }
        return null;
    }

    private static AppOrigin? FromConsole()
    {
        var console = GetConsoleWindow();
        if (console == 0) return null;
        var window = GetAncestor(console, 3 /* root owner */);
        if (window == 0 || !Desktop.IsVisible(window)) return null;
        var pid = Desktop.ProcessOf(window);
        return ProcessName(pid) is { } name ? new AppOrigin(pid, window, name) : null;
    }

    private static string? ProcessName(int pid)
    {
        try { using var p = Process.GetProcessById(pid); return p.ProcessName; }
        catch (ArgumentException) { return null; }
    }

    /// <summary>Parent, grandparent and so on, nearest first.</summary>
    private static List<(int Pid, string Name)> Parents()
    {
        var parentOf = new Dictionary<int, int>();
        var snapshot = CreateToolhelp32Snapshot(2 /* processes */, 0);
        if (snapshot == -1) return [];
        try
        {
            var entry = new ProcessEntry { Size = Marshal.SizeOf<ProcessEntry>() };
            for (var more = Process32First(snapshot, ref entry); more; more = Process32Next(snapshot, ref entry))
                parentOf[entry.Pid] = entry.ParentPid;
        }
        finally { CloseHandle(snapshot); }

        var result = new List<(int, string)>();
        using var self = Process.GetCurrentProcess();
        var (pid, childStarted) = (self.Id, self.StartTime);
        while (result.Count < 32 && parentOf.TryGetValue(pid, out var parent) && parent > 4)
        {
            try
            {
                using var p = Process.GetProcessById(parent);
                // Windows reuses IDs: a "parent" younger than its child is a stranger.
                if (p.StartTime > childStarted) break;
                childStarted = p.StartTime;
                result.Add((parent, p.ProcessName));
            }
            catch (Exception e) when (e is ArgumentException or Win32Exception or InvalidOperationException) { break; }
            pid = parent;
        }
        return result;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessEntry
    {
        public int Size, Usage, Pid;
        public IntPtr Heap;
        public int Module, Threads, ParentPid, Priority, Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string File;
    }

    [DllImport("kernel32.dll")] private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")] private static extern bool Process32First(IntPtr h, ref ProcessEntry e);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")] private static extern bool Process32Next(IntPtr h, ref ProcessEntry e);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] private static extern IntPtr GetConsoleWindow();
    [DllImport("kernel32.dll")] private static extern bool FreeConsole();
    [DllImport("kernel32.dll")] private static extern bool AttachConsole(uint pid);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr h, uint flags);
}

/// <summary>Finds the window to open for a chat.</summary>
public static class Desktop
{
    private static readonly string[] Editors = ["Code", "Code - Insiders", "VSCodium", "Cursor", "Windsurf"];

    /// <summary>
    /// The window the chat came from. Only an event with no known app (a script, say) falls back to an editor that
    /// has the folder open.
    /// </summary>
    /// <returns>Zero when there is no such window.</returns>
    public static IntPtr FindWindow(AppOrigin? origin, string cwd)
    {
        if (origin is null) return Pick(WindowsOf(PidsOf(Editors)), cwd, anyWillDo: false);
        if (origin.Window != 0 && IsVisible((IntPtr)origin.Window) && ProcessOf((IntPtr)origin.Window) == origin.Pid)
            return (IntPtr)origin.Window;
        var pids = PidsOf([origin.Name]); // by name too, because the app may have restarted since
        var own = pids.Contains(origin.Pid) ? WindowsOf([origin.Pid]) : [];
        return Pick(own.Count > 0 ? own : WindowsOf(pids), cwd, anyWillDo: true);
    }

    /// <summary>An app can have several windows: prefer the one showing the folder, then the most recently used.</summary>
    private static IntPtr Pick(List<(IntPtr Handle, string Title)> windows, string cwd, bool anyWillDo)
    {
        var i = WindowTitle.BestMatch(windows.Select(w => w.Title).ToList(), cwd);
        return i >= 0 ? windows[i].Handle : anyWillDo && windows.Count > 0 ? windows[0].Handle : 0;
    }

    private static HashSet<int> PidsOf(IEnumerable<string> names)
    {
        var pids = new HashSet<int>();
        foreach (var name in names)
            foreach (var p in Process.GetProcessesByName(name))
                using (p) pids.Add(p.Id);
        return pids;
    }

    /// <summary>Ordinary titled windows, front to back.</summary>
    public static List<(IntPtr Handle, string Title)> WindowsOf(HashSet<int> pids)
    {
        var found = new List<(IntPtr, string)>();
        if (pids.Count == 0) return found;
        EnumWindows((h, _) =>
        {
            if (!IsVisible(h) || !pids.Contains(ProcessOf(h)) || GetWindow(h, 4 /* owner */) != 0) return true;
            if ((GetWindowLongPtr(h, -20) & 0x80 /* TOOLWINDOW */) != 0) return true;
            var text = new StringBuilder(512);
            if (GetWindowText(h, text, text.Capacity) > 0) found.Add((h, text.ToString()));
            return true;
        }, 0);
        return found;
    }

    public static bool IsVisible(IntPtr h) => IsWindowVisible(h);

    public static int ProcessOf(IntPtr h)
    {
        GetWindowThreadProcessId(h, out var pid);
        return (int)pid;
    }

    private delegate bool EnumProc(IntPtr hwnd, IntPtr l);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
}
