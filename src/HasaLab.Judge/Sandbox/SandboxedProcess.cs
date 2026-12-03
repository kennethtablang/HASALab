using System.Diagnostics;
using System.Text;

namespace HasaLab.Judge.Sandbox;

/// <summary>What to launch. <see cref="Environment"/> replaces the parent environment entirely.</summary>
public sealed record ProcessSpec(
    string FileName,
    string Arguments,
    string WorkingDirectory,
    IReadOnlyDictionary<string, string> Environment);

public sealed record SandboxOptions
{
    public required int WallClockLimitMs { get; init; }
    public JobLimits Job { get; init; } = new();
    /// <summary>Characters captured per stream. Exceeding it on stdout or stderr kills the process (OLE).</summary>
    public int OutputLimitChars { get; init; } = 64 * 1024;
}

public sealed record ProcessOutcome(
    string Stdout,
    string Stderr,
    int ExitCode,
    long WallTimeMs,
    long UserCpuTimeMs,
    long PeakMemoryBytes,
    bool WallClockExceeded,
    bool OutputLimitExceeded);

/// <summary>
/// Runs one process inside a Job Object with a wall-clock watchdog and capped output capture.
/// This is the reusable core every language runner uses (§12.9, §13.5).
/// </summary>
public static class SandboxedProcess
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public static async Task<ProcessOutcome> RunAsync(ProcessSpec spec, string stdin, SandboxOptions options, CancellationToken ct = default)
    {
        var psi = new ProcessStartInfo(spec.FileName, spec.Arguments)
        {
            WorkingDirectory = spec.WorkingDirectory,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = Utf8NoBom,
            StandardOutputEncoding = Utf8NoBom,
            StandardErrorEncoding = Utf8NoBom,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        // Built-in compiler rule (§4.1): never inherit the system PATH or anything else from the parent.
        psi.Environment.Clear();
        foreach (var (key, value) in spec.Environment) psi.Environment[key] = value;

        using var job = new JobObject(options.Job);
        using var process = new Process { StartInfo = psi };

        var sw = Stopwatch.StartNew();
        process.Start();
        try
        {
            job.Assign(process);
        }
        catch
        {
            try { process.Kill(entireProcessTree: true); } catch { /* already gone */ }
            throw;
        }

        var outputExceeded = 0;
        void OnOverflow()
        {
            if (Interlocked.Exchange(ref outputExceeded, 1) == 0) job.Terminate();
        }

        var stdoutTask = PumpAsync(process.StandardOutput, options.OutputLimitChars, OnOverflow);
        var stderrTask = PumpAsync(process.StandardError, options.OutputLimitChars, OnOverflow);
        var stdinTask = FeedStdinAsync(process.StandardInput, stdin);

        var wallExceeded = false;
        using (var watchdog = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            watchdog.CancelAfter(options.WallClockLimitMs);
            try
            {
                await process.WaitForExitAsync(watchdog.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                job.Terminate();
                await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();   // caller cancelled: don't report a verdict
                wallExceeded = true;
            }
        }
        sw.Stop();

        // Anything the program left running (only possible when child processes are allowed) dies now,
        // which also closes the pipes so the pumps can finish.
        var cpuMs = job.UserCpuTimeMs;
        var peak = job.PeakProcessMemoryBytes;
        job.Terminate();

        var stdout = await stdoutTask.ConfigureAwait(false);
        var stderr = await stderrTask.ConfigureAwait(false);
        await stdinTask.ConfigureAwait(false);

        return new ProcessOutcome(
            stdout, stderr, process.ExitCode, sw.ElapsedMilliseconds, cpuMs, peak,
            wallExceeded, outputExceeded == 1);
    }

    private static async Task<string> PumpAsync(StreamReader reader, int limit, Action onOverflow)
    {
        var sb = new StringBuilder();
        var buffer = new char[8192];
        int n;
        while ((n = await reader.ReadAsync(buffer).ConfigureAwait(false)) > 0)
        {
            if (sb.Length + n > limit)
            {
                sb.Append(buffer, 0, limit - sb.Length);
                onOverflow();
                break;
            }
            sb.Append(buffer, 0, n);
        }
        return sb.ToString();
    }

    private static async Task FeedStdinAsync(StreamWriter writer, string stdin)
    {
        try
        {
            if (stdin.Length > 0) await writer.WriteAsync(stdin).ConfigureAwait(false);
            writer.Close();   // EOF for the student program
        }
        catch (IOException)
        {
            // The program exited (or was killed) without reading all of its input. Not an error.
            // Dispose now (its flush throws once, but it still marks itself disposed) so that
            // disposing the Process later doesn't throw on the broken pipe.
            try { writer.Dispose(); } catch (Exception e) when (e is IOException or ObjectDisposedException) { }
        }
    }
}
