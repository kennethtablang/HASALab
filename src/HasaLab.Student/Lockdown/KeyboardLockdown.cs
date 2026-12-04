using System.Diagnostics;
using System.Runtime.InteropServices;

namespace HasaLab.Student.Lockdown;

/// <summary>
/// §9.1 layer 2: the keys blocked during a locked-down session. <c>Alt+Tab</c>, the Windows key (and every Win+…
/// shortcut), <c>Alt+F4</c>, <c>Ctrl+Esc</c>, <c>Alt+Esc</c>, <c>Ctrl+Shift+Esc</c> and <c>PrtScn</c>. Typing, Tab
/// (between blanks), Ctrl+C/V and the editor's shortcuts keep working. <c>Ctrl+Alt+Del</c> can't be blocked by any
/// app (§9.4); HASA Guard turns off the options on that screen instead.
/// </summary>
public static class KeyFilter
{
    public const int Tab = 0x09, Escape = 0x1B, F4 = 0x73, PrintScreen = 0x2C, LeftWin = 0x5B, RightWin = 0x5C;

    public static bool Blocks(int virtualKey, bool alt, bool ctrl, bool win) => virtualKey switch
    {
        LeftWin or RightWin => true,
        PrintScreen => true,
        Tab when alt => true,
        Escape when alt || ctrl => true,
        F4 when alt => true,
        _ => win,   // anything pressed with Win held (Win+D, Win+R, Win+Tab…)
    };
}

/// <summary>A low-level keyboard hook (<c>WH_KEYBOARD_LL</c>) applying <see cref="KeyFilter"/> while installed.</summary>
public sealed class KeyboardHook : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100, WM_SYSKEYDOWN = 0x0104, WM_KEYUP = 0x0101, WM_SYSKEYUP = 0x0105;
    private const int LLKHF_ALTDOWN = 0x20;
    private const int VK_CONTROL = 0x11;

    private readonly HookProc _proc;   // kept alive while the hook is installed
    private IntPtr _hook;
    private bool _leftWin, _rightWin;

    public KeyboardHook() => _proc = OnKey;

    public bool IsInstalled => _hook != IntPtr.Zero;

    public void Install()
    {
        if (IsInstalled) return;
        using var module = Process.GetCurrentProcess().MainModule;
        _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(module?.ModuleName), 0);
    }

    public void Uninstall()
    {
        if (!IsInstalled) return;
        UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
        _leftWin = _rightWin = false;
    }

    private IntPtr OnKey(int code, IntPtr message, IntPtr data)
    {
        if (code >= 0)
        {
            var info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(data);
            var down = message is WM_KEYDOWN or WM_SYSKEYDOWN;
            var up = message is WM_KEYUP or WM_SYSKEYUP;
            if (info.vkCode == KeyFilter.LeftWin) _leftWin = down || (!up && _leftWin);
            if (info.vkCode == KeyFilter.RightWin) _rightWin = down || (!up && _rightWin);
            var alt = (info.flags & LLKHF_ALTDOWN) != 0;
            var ctrl = (GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0;
            if (KeyFilter.Blocks((int)info.vkCode, alt, ctrl, _leftWin || _rightWin)) return new IntPtr(1);
        }
        return CallNextHookEx(_hook, code, message, data);
    }

    public void Dispose() => Uninstall();

    private delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint vkCode, scanCode, flags, time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? name);
}

/// <summary>Monitor rectangles (in pixels) and window placement for the kiosk window (§9.1 layer 1).</summary>
public static class Monitors
{
    public readonly record struct Rect(int Left, int Top, int Right, int Bottom)
    {
        public int Width => Right - Left;
        public int Height => Bottom - Top;
    }

    public static IReadOnlyList<Rect> All()
    {
        var list = new List<Rect>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr monitor, IntPtr _, ref RECT _, IntPtr _) =>
        {
            var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (GetMonitorInfo(monitor, ref info)) list.Add(new Rect(info.rcMonitor.left, info.rcMonitor.top, info.rcMonitor.right, info.rcMonitor.bottom));
            return true;
        }, IntPtr.Zero);
        return list;
    }

    /// <summary>The whole monitor the window is on (not just its work area: the taskbar is covered too).</summary>
    public static Rect Of(IntPtr window)
    {
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfo(MonitorFromWindow(window, 2), ref info);
        return new Rect(info.rcMonitor.left, info.rcMonitor.top, info.rcMonitor.right, info.rcMonitor.bottom);
    }

    /// <summary>Places a window over <paramref name="rect"/>, above everything (or back to normal z-order).</summary>
    public static void Place(IntPtr window, Rect rect, bool topmost) =>
        SetWindowPos(window, topmost ? new IntPtr(-1) : new IntPtr(-2), rect.Left, rect.Top, rect.Width, rect.Height, 0x0040 /* SHOWWINDOW */);

    public static void SetTopmost(IntPtr window, bool topmost) =>
        SetWindowPos(window, topmost ? new IntPtr(-1) : new IntPtr(-2), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 /* NOSIZE|NOMOVE|NOACTIVATE */);

    private delegate bool MonitorEnumProc(IntPtr monitor, IntPtr hdc, ref RECT rect, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int left, top, right, bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor, rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int cx, int cy, uint flags);
}
