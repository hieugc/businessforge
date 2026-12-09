using System.Data.Common;
using System.Diagnostics;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Execution;
using static BusinessForge.Infrastructure.Persistence.Outbox.PostgresOutboxCommand;

namespace BusinessForge.Infrastructure.Persistence.Outbox;

public sealed class PostgresOutboxDispatcher : IOutboxDispatcher, IOutboxClaimSource
{
    public const string ActivitySourceName = "BusinessForge.Execution.Outbox";
    private static readonly ActivitySource ActivitySource = new(ActivitySourceName);
    private const string StaleCode = "OUTBOX_STALE_CLAIM";
    private const string ExactClaim = """
        workspace_id = @workspace AND project_id = @project AND message_id = @id AND state = 'claimed'
        AND attempt = @attempt AND fence = @fence AND lease_until = @lease_until AND lease_until > @now
        """;

    private readonly DbDataSource _database;
    private readonly WorkspaceProject _scope;
    private readonly TimeProvider _clock;
    private readonly IOutboxPublisher _publisher;
    private readonly int _maxAttempts;

    public PostgresOutboxDispatcher(DbDataSource database, WorkspaceProject authorizedScope, TimeProvider clock,
        IOutboxPublisher publisher, int maxAttempts = 4)
    {
        RequireScope(authorizedScope);
        if (maxAttempts is < 1 or > 10) throw new ArgumentOutOfRangeException(nameof(maxAttempts));
        _database = database;
        _scope = authorizedScope;
        _clock = clock;
        _publisher = publisher;
        _maxAttempts = maxAttempts;
    }

    public async Task<OutboxClaim?> ClaimAsync(TimeSpan lease, CancellationToken cancellationToken)
    {
        if (lease < TimeSpan.FromSeconds(1) || lease > TimeSpan.FromHours(1))
            throw new ArgumentOutOfRangeException(nameof(lease));
        var now = _clock.GetUtcNow();
        await using var connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using (var expire = Create(connection, transaction, """
            UPDATE bf_execution_outbox SET state = 'dead-letter', lease_until = NULL, outcome_code = 'OUTBOX_LEASE_EXHAUSTED'
            WHERE workspace_id = @workspace AND project_id = @project AND state = 'claimed'
                AND lease_until <= @now AND attempt >= @max_attempts
            """, _scope, ("now", now), ("max_attempts", _maxAttempts)))
        {
            await expire.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        await using var command = Create(connection, transaction, $"""
            WITH candidate AS (
                SELECT message_id FROM bf_execution_outbox
                WHERE workspace_id = @workspace AND project_id = @project AND attempt < @max_attempts AND
                    ((state = 'ready' AND next_at <= @now) OR (state = 'claimed' AND lease_until <= @now))
                ORDER BY next_at, message_id LIMIT 1 FOR UPDATE SKIP LOCKED
            )
            UPDATE bf_execution_outbox AS target SET state = 'claimed', attempt = attempt + 1, fence = fence + 1,
                lease_until = @expires
            WHERE target.workspace_id = @workspace AND target.project_id = @project AND
                target.message_id = (SELECT message_id FROM candidate)
            RETURNING {EnvelopeColumns}, attempt, fence, lease_until
            """, _scope, ("now", now), ("max_attempts", _maxAttempts), ("expires", now.Add(lease)));
        OutboxClaim? claim = null;
        await using (var row = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
        {
            if (await row.ReadAsync(cancellationToken).ConfigureAwait(false))
                claim = new(Read(row, _scope), row.GetInt32(7), row.GetInt64(8), row.GetFieldValue<DateTimeOffset>(9));
        }
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return claim;
    }

    public async Task<DispatchOutcome> DispatchAsync(OutboxClaim claim, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (claim.Message.Scope != _scope || claim.Attempt is < 1 || claim.Attempt > _maxAttempts || claim.Fence < 1)
            return Stale();
        var message = await ReadCurrentAsync(claim, cancellationToken).ConfigureAwait(false);
        if (message is null) return Stale();

        using var activity = ActivitySource.StartActivity("outbox publish", ActivityKind.Producer);
        activity?.SetTag("messaging.message.id", message.MessageId);
        activity?.SetTag("businessforge.trace.id", message.TraceId);
        activity?.SetTag("businessforge.correlation.id", message.CorrelationId);
        activity?.SetTag("businessforge.outbox.attempt", claim.Attempt);

        // An interrupted publish leaves the lease intact. A later worker can safely replay the same message ID.
        var published = await _publisher.PublishAsync(message, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        var result = await RecordOutcomeAsync(claim, published, cancellationToken).ConfigureAwait(false);
        activity?.SetTag("businessforge.outbox.disposition", result.Disposition.ToString());
        return result;
    }

    private async Task<OutboxEnvelope?> ReadCurrentAsync(OutboxClaim claim, CancellationToken cancellationToken)
    {
        await using var connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = ForClaim(connection, claim, _clock.GetUtcNow(),
            $"SELECT {EnvelopeColumns} FROM bf_execution_outbox WHERE {ExactClaim}");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Read(reader, _scope) : null;
    }

    private async Task<DispatchOutcome> RecordOutcomeAsync(OutboxClaim claim, OutboxPublishResult published,
        CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow();
        var (state, disposition, next, code) = published switch
        {
            OutboxPublishResult.Acknowledged => ("sent", DispatchDisposition.Sent, (DateTimeOffset?)null, (string?)null),
            OutboxPublishResult.Retryable when claim.Attempt < _maxAttempts =>
                ("ready", DispatchDisposition.RetryScheduled, now.AddSeconds(1 << claim.Attempt), "OUTBOX_PUBLISH_RETRY"),
            OutboxPublishResult.Retryable => ("dead-letter", DispatchDisposition.DeadLetter, null, "OUTBOX_RETRY_EXHAUSTED"),
            OutboxPublishResult.Rejected => ("dead-letter", DispatchDisposition.DeadLetter, null, "OUTBOX_PUBLISH_REJECTED"),
            _ => throw new ArgumentOutOfRangeException(nameof(published))
        };

        await using var connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = ForClaim(connection, claim, now, $"""
            UPDATE bf_execution_outbox SET state = @state, lease_until = NULL, outcome_code = CAST(@code AS varchar),
              sent_at = CASE WHEN @state = 'sent' THEN @now ELSE NULL END,
              next_at = COALESCE(CAST(@next AS timestamptz), next_at)
            WHERE {ExactClaim}
            """, ("state", state), ("next", next), ("code", code));
        var changed = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return changed == 1 ? new(disposition, next, code) : Stale();
    }

    private DbCommand ForClaim(DbConnection connection, OutboxClaim claim, DateTimeOffset now, string sql,
        params (string Name, object? Value)[] additional) => Create(connection, null, sql, _scope,
        [("id", claim.Message.MessageId), ("attempt", claim.Attempt), ("fence", claim.Fence),
            ("lease_until", claim.LeaseUntilUtc), ("now", now), ..additional]);

    private static DispatchOutcome Stale() => new(DispatchDisposition.StaleClaim, null, StaleCode);
}
