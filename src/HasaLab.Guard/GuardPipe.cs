using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading.Channels;

namespace HasaLab.Guard;

/// <summary>
/// HASA Guard's end of the pipe. One client at a time. The client must be the installed HASA Student
/// (<see cref="GuardOptions.StudentPath"/>); its Windows session and user come from its process token, so the
/// lockdown always applies to the student actually sitting at the PC.
/// </summary>
public sealed class GuardPipeServer(GuardEngine engine, GuardOptions options, Action<string> log, UpdateInstaller? updates = null)
{
    public async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var pipe = CreatePipe();
                await pipe.WaitForConnectionAsync(ct);
                if (Identify(pipe) is not { } client)
                {
                    log("A program that isn't HASA Student tried to connect; refused.");
                    continue;
                }
                await ServeAsync(pipe, client, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (IOException)
            {
                // The client went away; wait for the next one.
            }
        }
    }

    private NamedPipeServerStream CreatePipe()
    {
        var security = new PipeSecurity();
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));
        if (WindowsIdentity.GetCurrent().User is { } me)   // the Guard's own account (LocalSystem as a service; the tester in tests)
            security.AddAccessRule(new PipeAccessRule(me, PipeAccessRights.FullControl, AccessControlType.Allow));
        return NamedPipeServerStreamAcl.Create(options.PipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous,
            0, 0, security);
    }

    private GuardClient? Identify(NamedPipeServerStream pipe)
    {
        if (!Native.GetNamedPipeClientProcessId(pipe.SafePipeHandle.DangerousGetHandle(), out var pid)) return null;
        var path = ProcessPath(pid);
        if (options.StudentPath is { } expected && !string.Equals(path, Path.GetFullPath(expected), StringComparison.OrdinalIgnoreCase)) return null;
        Native.ProcessIdToSessionId(pid, out var session);
        var sid = ProcessUserSid(pid);
        return sid is null ? null : new GuardClient((int)pid, (int)session, sid);
    }

    private async Task ServeAsync(NamedPipeServerStream pipe, GuardClient client, CancellationToken ct)
    {
        using var reader = new StreamReader(pipe, leaveOpen: true);
        await using var writer = new StreamWriter(pipe, leaveOpen: true) { AutoFlush = true };
        var outbox = Channel.CreateUnbounded<GuardEvent>();
        void Forward(GuardEvent e) => outbox.Writer.TryWrite(e);
        engine.Event += Forward;
        if (updates is not null) updates.Event += Forward;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var sending = Task.Run(async () =>
        {
            await foreach (var e in outbox.Reader.ReadAllAsync(stop.Token))
                await writer.WriteLineAsync(GuardProtocol.Write(e).AsMemory(), stop.Token);
        }, stop.Token);
        try
        {
            Forward(engine.Status());
            while (await reader.ReadLineAsync(ct) is { } line)
            {
                if (GuardProtocol.Read<GuardRequest>(line) is not { } request) continue;
                switch (request.Kind)
                {
                    case GuardRequestKind.Engage:
                        engine.Engage(client, request.Policy ?? new GuardPolicy());
                        break;
                    case GuardRequestKind.Release:
                        engine.Release(string.IsNullOrWhiteSpace(request.Reason) ? "The session ended" : request.Reason);
                        break;
                    case GuardRequestKind.HubAlive:
                        engine.HubAlive();
                        break;
                    case GuardRequestKind.Unlock:
                        engine.Unlock(request.Code);
                        break;
                    case GuardRequestKind.Status:
                        Forward(engine.Status());
                        break;
                    case GuardRequestKind.InstallUpdate when updates is not null:
                        updates.Request(client, request.Feed);
                        break;
                    case GuardRequestKind.InstallUpdate:
                        Forward(new GuardEvent(GuardEventKind.UpdateFailed, Message: "This HASA Guard doesn't install updates."));
                        break;
                }
            }
        }
        finally
        {
            engine.Event -= Forward;
            if (updates is not null) updates.Event -= Forward;
            outbox.Writer.TryComplete();
            await stop.CancelAsync();
            try { await sending; } catch (OperationCanceledException) { } catch (IOException) { }
        }
        // The lockdown stays on while HASA Student runs (it reconnects); GuardEngine.Tick releases it if the process is gone.
    }

    private static string? ProcessPath(uint pid)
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

    private static string? ProcessUserSid(uint pid)
    {
        var process = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (process == IntPtr.Zero) return null;
        try
        {
            if (!Native.OpenProcessToken(process, Native.TOKEN_QUERY, out var token)) return null;
            try
            {
                using var identity = new WindowsIdentity(token);
                return identity.User?.Value;
            }
            finally
            {
                Native.CloseHandle(token);
            }
        }
        finally
        {
            Native.CloseHandle(process);
        }
    }

    private static class Native
    {
        public const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        public const uint TOKEN_QUERY = 0x0008;

        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool GetNamedPipeClientProcessId(IntPtr pipe, out uint pid);
        [DllImport("kernel32.dll")] public static extern bool ProcessIdToSessionId(uint pid, out uint session);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("advapi32.dll", SetLastError = true)] public static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW")]
        public static extern bool QueryFullProcessImageName(IntPtr process, int flags, char[] name, ref uint size);
        [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr handle);
    }
}

/// <summary>
/// HASA Student's end of the pipe. <see cref="ConnectAsync"/> returns false when HASA Guard isn't installed or isn't
/// running, which HASA Student reports to the teacher as an unprotected PC.
/// </summary>
public sealed class GuardConnection : IAsyncDisposable
{
    private readonly string _pipeName;
    private NamedPipeClientStream? _pipe;
    private StreamWriter? _writer;
    private Task? _reading;
    private readonly SemaphoreSlim _send = new(1, 1);

    public GuardConnection(string pipeName = GuardProtocol.PipeName) => _pipeName = pipeName;

    public bool IsConnected => _pipe is { IsConnected: true };

    /// <summary>Raised on a background thread.</summary>
    public event Action<GuardEvent>? EventReceived;

    /// <summary>Raised when the pipe closes (the Guard stopped or restarted).</summary>
    public event Action? Disconnected;

    public async Task<bool> ConnectAsync(TimeSpan timeout, CancellationToken ct = default)
    {
        if (IsConnected) return true;
        await DisposePipeAsync();
        var pipe = new NamedPipeClientStream(".", _pipeName, PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
        try
        {
            await pipe.ConnectAsync((int)timeout.TotalMilliseconds, ct);
        }
        catch (Exception e) when (e is TimeoutException or IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            await pipe.DisposeAsync();
            return false;
        }
        _pipe = pipe;
        _writer = new StreamWriter(pipe, leaveOpen: true) { AutoFlush = true };
        _reading = Task.Run(() => ReadAsync(pipe));
        return true;
    }

    public async Task<bool> SendAsync(GuardRequest request)
    {
        if (_writer is not { } writer || !IsConnected) return false;
        await _send.WaitAsync();
        try
        {
            await writer.WriteLineAsync(GuardProtocol.Write(request));
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        finally
        {
            _send.Release();
        }
    }

    private async Task ReadAsync(NamedPipeClientStream pipe)
    {
        try
        {
            using var reader = new StreamReader(pipe, leaveOpen: true);
            while (await reader.ReadLineAsync() is { } line)
                if (GuardProtocol.Read<GuardEvent>(line) is { } e) EventReceived?.Invoke(e);
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException)
        {
        }
        Disconnected?.Invoke();
    }

    private async Task DisposePipeAsync()
    {
        if (_writer is not null) await _writer.DisposeAsync().AsTask().ContinueWith(_ => { });
        _writer = null;
        if (_pipe is not null) await _pipe.DisposeAsync();
        _pipe = null;
    }

    public async ValueTask DisposeAsync()
    {
        await DisposePipeAsync();
        if (_reading is not null) await Task.WhenAny(_reading, Task.Delay(1000));
    }
}
