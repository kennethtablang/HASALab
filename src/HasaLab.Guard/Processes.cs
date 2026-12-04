using System.ComponentModel;
using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;

namespace HasaLab.Guard;

/// <param name="Path">Full image path, or null when Windows won't say (protected system processes).</param>
public sealed record ProcessInfo(int Pid, int ParentPid, int SessionId, string Name, string? Path);

/// <summary>Listing and ending processes, so tests can use a fake.</summary>
public interface IProcessControl
{
    IReadOnlyList<ProcessInfo> Snapshot();
    bool Kill(int pid);
}

/// <summary>
/// §9.2 whitelist, as rules. During a session a process in the student's Windows session may run when it is:
/// part of HASA Lab (its install folder: HASA Student, the compilers, the sandbox), started by HASA Student (the
/// compilers and the student's compiled program), a Windows component (under the Windows folder) that isn't a tool
/// students could use to get around the lockdown, or on the lab's extra allow list (e.g. the antivirus tray). Anything
/// else is ended. Processes in other Windows sessions (services, other users) are never touched.
/// </summary>
public sealed class ProcessRules
{
    /// <summary>Windows programs a student could use during a test: shells, editors, browsers, admin tools, Task Manager.</summary>
    public static readonly IReadOnlySet<string> BlockedWindowsApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "cmd", "powershell", "pwsh", "powershell_ise", "wt", "WindowsTerminal", "OpenConsole", "notepad", "write", "wordpad", "mspaint",
        "taskmgr", "regedit", "regedt32", "mmc", "control", "msconfig", "resmon", "perfmon", "eventvwr", "mstsc", "msedge",
        "iexplore", "SnippingTool", "ScreenSketch", "charmap", "magnify", "psr", "certmgr", "wscript", "cscript", "mshta",
        "rundll32", "msiexec", "bash", "wsl", "ftp", "telnet", "curl", "CalculatorApp", "calc",
    };

    private readonly string _windowsFolder;
    private readonly IReadOnlyList<string> _hasaFolders;
    private readonly IReadOnlySet<string> _extraNames;
    private readonly IReadOnlyList<string> _extraFolders;

    /// <param name="hasaFolders">HASA Lab's install folders (HASA Student, toolchains, sandbox).</param>
    /// <param name="extraAllowed">Lab-specific allowances: process names ("avgui") or folders ("C:\Program Files\ESET\").</param>
    public ProcessRules(IEnumerable<string> hasaFolders, IEnumerable<string>? extraAllowed = null, string? windowsFolder = null)
    {
        _windowsFolder = Folder(windowsFolder ?? Environment.GetFolderPath(Environment.SpecialFolder.Windows));
        _hasaFolders = [.. hasaFolders.Where(f => !string.IsNullOrWhiteSpace(f)).Select(Folder)];
        var extra = (extraAllowed ?? []).Where(e => !string.IsNullOrWhiteSpace(e)).ToList();
        _extraFolders = [.. extra.Where(e => e.Contains('\\')).Select(Folder)];
        _extraNames = new HashSet<string>(extra.Where(e => !e.Contains('\\')).Select(e => System.IO.Path.GetFileNameWithoutExtension(e)), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Strict lockdown (§9.1 layer 6): Explorer is ended too.</summary>
    public bool BlockExplorer { get; init; }

    /// <summary>Null when the process may run, otherwise why it is ended (for the teacher's violation feed).</summary>
    public string? Check(ProcessInfo process, int sessionId, int studentPid, IReadOnlyDictionary<int, ProcessInfo> all)
    {
        if (process.SessionId != sessionId || process.Pid == studentPid || process.Pid <= 4) return null;
        if (DescendsFrom(process, studentPid, all)) return null;
        var name = process.Name;
        if (process.Path is not { Length: > 0 } path)
            return BlockedWindowsApps.Contains(name) ? $"{name} isn't allowed during the session." : null;   // protected system process
        if (_extraNames.Contains(name) || _extraFolders.Any(f => path.StartsWith(f, StringComparison.OrdinalIgnoreCase))) return null;
        if (_hasaFolders.Any(f => path.StartsWith(f, StringComparison.OrdinalIgnoreCase))) return null;
        if (path.StartsWith(_windowsFolder, StringComparison.OrdinalIgnoreCase))
        {
            if (name.Equals("explorer", StringComparison.OrdinalIgnoreCase)) return BlockExplorer ? "Explorer is closed during a strict session." : null;
            return BlockedWindowsApps.Contains(name) ? $"{name} isn't allowed during the session." : null;
        }
        return $"{name} isn't allowed during the session.";
    }

    /// <summary>Started by HASA Student, directly or through a compiler (gcc → cc1 → as …).</summary>
    private static bool DescendsFrom(ProcessInfo process, int ancestor, IReadOnlyDictionary<int, ProcessInfo> all)
    {
        var current = process;
        for (var depth = 0; depth < 16; depth++)
        {
            if (current.ParentPid == ancestor) return true;
            if (!all.TryGetValue(current.ParentPid, out var parent) || parent.Pid == current.Pid) return false;
            current = parent;
        }
        return false;
    }

    private static string Folder(string path) => path.TrimEnd('\\') + "\\";
}

/// <summary>
/// §9.1 layer 4: watches the student's Windows session for processes the rules don't allow and ends them. Uses WMI
/// process-start events when available (the service runs as LocalSystem) and polls every second as well, so a missed
/// event costs at most a second.
/// </summary>
public sealed class ProcessWatchdog : IDisposable
{
    private readonly IProcessControl _processes;
    private readonly ProcessRules _rules;
    private readonly int _sessionId;
    private readonly int _studentPid;
    private readonly Action<ProcessInfo, string> _blocked;
    private readonly HashSet<int> _allowed = [];
    private readonly Lock _gate = new();
    private ITimer? _timer;
    private ManagementEventWatcher? _wmi;

    public ProcessWatchdog(IProcessControl processes, ProcessRules rules, int sessionId, int studentPid, Action<ProcessInfo, string> blocked)
    {
        _processes = processes;
        _rules = rules;
        _sessionId = sessionId;
        _studentPid = studentPid;
        _blocked = blocked;
    }

    public void Start(TimeProvider clock, bool useWmi)
    {
        Scan();
        _timer = clock.CreateTimer(_ => Scan(), null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
        if (!useWmi) return;
        try
        {
            _wmi = new ManagementEventWatcher(new WqlEventQuery("SELECT ProcessID FROM Win32_ProcessStartTrace"));
            _wmi.EventArrived += (_, _) => Scan();
            _wmi.Start();
        }
        catch (Exception e) when (e is ManagementException or UnauthorizedAccessException or COMException)
        {
            _wmi?.Dispose();
            _wmi = null;   // not elevated: polling alone
        }
    }

    /// <summary>One pass over the session's processes. Returns the ones ended.</summary>
    public IReadOnlyList<ProcessInfo> Scan()
    {
        lock (_gate)
        {
            var snapshot = _processes.Snapshot();
            var all = snapshot.GroupBy(p => p.Pid).ToDictionary(g => g.Key, g => g.First());
            var ended = new List<ProcessInfo>();
            _allowed.IntersectWith(all.Keys);
            foreach (var process in snapshot)
            {
                if (_allowed.Contains(process.Pid)) continue;
                var reason = _rules.Check(process, _sessionId, _studentPid, all);
                if (reason is null)
                {
                    _allowed.Add(process.Pid);
                    continue;
                }
                if (_processes.Kill(process.Pid))
                {
                    ended.Add(process);
                    _blocked(process, reason);
                }
            }
            return ended;
        }
    }

    public void Dispose()
    {
        _timer?.Dispose();
        _wmi?.Stop();
        _wmi?.Dispose();
    }
}

/// <summary>The real process list (with parents and image paths, via the Toolhelp snapshot) and termination.</summary>
public sealed class WindowsProcesses : IProcessControl
{
    public IReadOnlyList<ProcessInfo> Snapshot()
    {
        var list = new List<ProcessInfo>();
        var snapshot = Native.CreateToolhelp32Snapshot(Native.TH32CS_SNAPPROCESS, 0);
        if (snapshot == Native.InvalidHandle) return list;
        try
        {
            var entry = new Native.PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf<Native.PROCESSENTRY32>() };
            if (!Native.Process32First(snapshot, ref entry)) return list;
            do
            {
                var pid = (int)entry.th32ProcessID;
                Native.ProcessIdToSessionId(entry.th32ProcessID, out var session);
                list.Add(new ProcessInfo(pid, (int)entry.th32ParentProcessID, (int)session,
                    System.IO.Path.GetFileNameWithoutExtension(entry.szExeFile), ImagePath(entry.th32ProcessID)));
            }
            while (Native.Process32Next(snapshot, ref entry));
        }
        finally
        {
            Native.CloseHandle(snapshot);
        }
        return list;
    }

    public bool Kill(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            process.Kill(entireProcessTree: false);
            return true;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or Win32Exception or NotSupportedException)
        {
            return false;
        }
    }

    private static string? ImagePath(uint pid)
    {
        var handle = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (handle == IntPtr.Zero) return null;
        try
        {
            var buffer = new char[1024];
            var size = (uint)buffer.Length;
            return Native.QueryFullProcessImageName(handle, 0, buffer, ref size) ? new string(buffer, 0, (int)size) : null;
        }
        finally
        {
            Native.CloseHandle(handle);
        }
    }

    private static class Native
    {
        public const uint TH32CS_SNAPPROCESS = 0x2;
        public const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        public static readonly IntPtr InvalidHandle = new(-1);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct PROCESSENTRY32
        {
            public uint dwSize;
            public uint cntUsage;
            public uint th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public uint th32ModuleID;
            public uint cntThreads;
            public uint th32ParentProcessID;
            public int pcPriClassBase;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile;
        }

        [DllImport("kernel32.dll", SetLastError = true)] public static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")] public static extern bool Process32First(IntPtr snapshot, ref PROCESSENTRY32 entry);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")] public static extern bool Process32Next(IntPtr snapshot, ref PROCESSENTRY32 entry);
        [DllImport("kernel32.dll")] public static extern bool ProcessIdToSessionId(uint pid, out uint session);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW")]
        public static extern bool QueryFullProcessImageName(IntPtr process, int flags, char[] name, ref uint size);
        [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr handle);
    }
}
