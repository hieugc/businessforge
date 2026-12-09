using BusinessForge.Application.Abstractions.Execution;

namespace BusinessForge.ControlApi.Persistence.Scheduling;

/// <summary>Executes only explicitly installed, pinned domain handlers; the job store fences outcomes.</summary>
public sealed class ScheduledDomainJobExecutor(
    PostgresScheduledJobDispatcher jobs, IEnumerable<IScheduledDomainJobHandler> handlers) : IJobExecutor
{
    private readonly IReadOnlyDictionary<(string Id, string Version), IScheduledDomainJobHandler> _handlers =
        handlers.ToDictionary(handler => (handler.HandlerId, handler.HandlerVersion));

    public async Task<JobOutcome> RunAsync(JobClaim claim, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var payload = await jobs.ReadClaimedPayloadAsync(claim, cancellationToken);
        if (payload is null)
            return new(JobDisposition.StaleClaim, null, "JOB_STALE_CLAIM");
        if (!_handlers.TryGetValue((payload.HandlerId, payload.HandlerVersion), out var handler))
            return await jobs.FinishAsync(claim, false, "JOB_HANDLER_NOT_REGISTERED", cancellationToken, allowRetry: false);

        var trace = claim.JobId.Value.ToString("N");
        ScheduledJobAttemptResult result;
        try
        {
            result = await handler.ExecuteAsync(new(claim, payload, trace), cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // No acknowledgement on shutdown. A later lease reuses the same idempotency key.
            throw;
        }
        catch (Exception)
        {
            // Exception messages may contain sensitive external details; store only a stable code.
            result = new(ScheduledJobAttemptStatus.Retryable, "JOB_HANDLER_FAILED");
        }

        cancellationToken.ThrowIfCancellationRequested();
        return await jobs.FinishAsync(claim, result.Status == ScheduledJobAttemptStatus.Completed,
            SafeCode(result.Code), cancellationToken, result.Status == ScheduledJobAttemptStatus.Retryable);
    }

    private static string SafeCode(string? value) =>
        value is { Length: >= 5 and <= 64 } && value.StartsWith("JOB_", StringComparison.Ordinal) &&
        value.All(ch => char.IsAsciiLetterUpper(ch) || char.IsAsciiDigit(ch) || ch == '_')
            ? value
            : "JOB_HANDLER_REJECTED";
}
