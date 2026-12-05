using System.Runtime.InteropServices;
using System.Security.Principal;
using HasaLab.Guard;

namespace HasaLab.Guard.Service;

/// <summary>
/// Starts HASA Student on the student's desktop after an update (the service runs in session 0, as LocalSystem):
/// the signed-in user's token for that Windows session, their environment, <c>winsta0\default</c>. Only if the session
/// still belongs to the student who asked for the update.
/// </summary>
internal sealed class WindowsAppLauncher(Action<string> log) : IAppLauncher
{
    public bool StartAsUser(string exePath, int sessionId, string userSid)
    {
        if (!Native.WTSQueryUserToken((uint)sessionId, out var token)) return false;   // nobody signed in there now
        var environment = IntPtr.Zero;
        try
        {
            using (var identity = new WindowsIdentity(token))
                if (!string.Equals(identity.User?.Value, userSid, StringComparison.OrdinalIgnoreCase)) return false;
            if (!Native.CreateEnvironmentBlock(out environment, token, false)) environment = IntPtr.Zero;
            var startup = new Native.STARTUPINFO { cb = Marshal.SizeOf<Native.STARTUPINFO>(), lpDesktop = @"winsta0\default" };
            var commandLine = $"\"{exePath}\"";
            if (!Native.CreateProcessAsUser(token, exePath, commandLine, IntPtr.Zero, IntPtr.Zero, false, Native.CREATE_UNICODE_ENVIRONMENT,
                    environment, Path.GetDirectoryName(exePath), ref startup, out var process))
            {
                log($"HASA Student couldn't be restarted (error {Marshal.GetLastWin32Error()}).");
                return false;
            }
            Native.CloseHandle(process.hThread);
            Native.CloseHandle(process.hProcess);
            return true;
        }
        finally
        {
            if (environment != IntPtr.Zero) Native.DestroyEnvironmentBlock(environment);
            Native.CloseHandle(token);
        }
    }

    private static class Native
    {
        public const uint CREATE_UNICODE_ENVIRONMENT = 0x00000400;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct STARTUPINFO
        {
            public int cb;
            public string? lpReserved;
            public string? lpDesktop;
            public string? lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2;
            public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct PROCESS_INFORMATION
        {
            public IntPtr hProcess, hThread;
            public int dwProcessId, dwThreadId;
        }

        [DllImport("wtsapi32.dll", SetLastError = true)] public static extern bool WTSQueryUserToken(uint sessionId, out IntPtr token);
        [DllImport("userenv.dll", SetLastError = true)] public static extern bool CreateEnvironmentBlock(out IntPtr environment, IntPtr token, bool inherit);
        [DllImport("userenv.dll", SetLastError = true)] public static extern bool DestroyEnvironmentBlock(IntPtr environment);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool CloseHandle(IntPtr handle);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "CreateProcessAsUserW")]
        public static extern bool CreateProcessAsUser(IntPtr token, string? application, string? commandLine, IntPtr processAttributes,
            IntPtr threadAttributes, bool inheritHandles, uint creationFlags, IntPtr environment, string? currentDirectory,
            ref STARTUPINFO startupInfo, out PROCESS_INFORMATION processInformation);
    }
}
