namespace BusinessForge.Application.Abstractions.Execution;

public interface IOutboxClaimSource
{
    Task<OutboxClaim?> ClaimAsync(TimeSpan lease, CancellationToken cancellationToken);
}

public interface IOutboxPublisher
{
    /// <summary>An acknowledgment means the transport has durably accepted the stable message ID.</summary>
    Task<OutboxPublishResult> PublishAsync(OutboxEnvelope message, CancellationToken cancellationToken);
}

public enum OutboxPublishResult { Acknowledged, Retryable, Rejected }
