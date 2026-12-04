using System.Threading.Channels;
using HasaLab.Core.Models;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace HasaLab.Judge;

/// <summary>A submission waiting for the official judge. <see cref="Tag"/> carries caller data (e.g. the submission id).</summary>
public sealed record SubmissionJob(Guid JobId, JudgeRequest Request, object? Tag = null);

public sealed record JudgedSubmission(SubmissionJob Job, JudgeResult Result);

/// <summary>
/// The official judging queue on the teacher PC (§13.6): a <see cref="Channel{T}"/> drained by
/// N parallel workers. Callers await the verdict or listen to <see cref="Judged"/>.
/// </summary>
public sealed class JudgeService(JudgeEngine engine, JudgeOptions options, ILogger<JudgeService>? logger = null)
    : BackgroundService
{
    private readonly ILogger _log = logger ?? (ILogger)NullLogger.Instance;
    private readonly Channel<(SubmissionJob Job, TaskCompletionSource<JudgeResult> Done)> _queue =
        Channel.CreateUnbounded<(SubmissionJob, TaskCompletionSource<JudgeResult>)>(new UnboundedChannelOptions { SingleReader = false });

    private int _pending;

    /// <summary>Raised on a worker thread after each job finishes.</summary>
    public event EventHandler<JudgedSubmission>? Judged;

    public int PendingCount => Volatile.Read(ref _pending);

    public Task<JudgeResult> EnqueueAsync(SubmissionJob job)
    {
        var done = new TaskCompletionSource<JudgeResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        Interlocked.Increment(ref _pending);
        if (!_queue.Writer.TryWrite((job, done)))
        {
            Interlocked.Decrement(ref _pending);
            throw new InvalidOperationException("The judge is shutting down.");
        }
        return done.Task;
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _log.LogInformation("HASA Judge started with {Workers} workers", options.WorkerCount);
        var workers = Enumerable.Range(0, options.WorkerCount).Select(_ => WorkerAsync(stoppingToken));
        return Task.WhenAll(workers);
    }

    private async Task WorkerAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var (job, done) in _queue.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
            {
                try
                {
                    var result = await engine.JudgeAsync(job.Request, stoppingToken).ConfigureAwait(false);
                    done.TrySetResult(result);
                    Judged?.Invoke(this, new JudgedSubmission(job, result));
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    done.TrySetCanceled(stoppingToken);
                }
                catch (Exception e)
                {
                    _log.LogError(e, "Judging job {JobId} failed", job.JobId);
                    var result = JudgeResult.SystemError("The judge failed unexpectedly: " + e.Message, job.Request.TestCases.Count);
                    done.TrySetResult(result);
                    Judged?.Invoke(this, new JudgedSubmission(job, result));
                }
                finally
                {
                    Interlocked.Decrement(ref _pending);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Stopping: jobs still queued are cancelled so nobody waits on them forever.
            while (_queue.Reader.TryRead(out var left))
            {
                left.Done.TrySetCanceled(stoppingToken);
                Interlocked.Decrement(ref _pending);
            }
        }
    }

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        _queue.Writer.TryComplete();
        return base.StopAsync(cancellationToken);
    }
}
