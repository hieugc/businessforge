using System.Text.Json;

namespace BusinessForge.Application.Abstractions.Execution;

// Tasks: EX-04
public interface IScheduledJobDispatcher
{
    Task<ContractResult<ScheduledJobId>> EnqueueAsync(
        JobScheduleRef schedule, DateTimeOffset fireTimeUtc, ScheduledJobPayload payload,
        CancellationToken cancellationToken);

    Task<JobClaim?> ClaimAsync(string workerId, TimeSpan lease, CancellationToken cancellationToken);
}

public interface IJobExecutor
{
    Task<JobOutcome> RunAsync(JobClaim claim, CancellationToken cancellationToken);
}

/// <summary>Handlers must use the stable JobId to deduplicate effects across expired leases.</summary>
public interface IScheduledDomainJobHandler
{
    string HandlerId { get; }
    string HandlerVersion { get; }
    Task<ScheduledJobAttemptResult> ExecuteAsync(
        ScheduledJobInvocation invocation, CancellationToken cancellationToken);
}

public sealed record ScheduledJobInvocation(JobClaim Claim, ScheduledJobPayload Payload, string TraceId);
public enum ScheduledJobAttemptStatus { Completed, Retryable, PermanentFailure }
public sealed record ScheduledJobAttemptResult(ScheduledJobAttemptStatus Status, string? Code = null);

public sealed record JobScheduleRef(WorkspaceProject Scope, string ScheduleId);
public readonly record struct ScheduledJobId(Guid Value);
public sealed record ScheduledJobPayload(string HandlerId, string HandlerVersion, string RevisionDigest, JsonElement Data);
public sealed record JobClaim(JobScheduleRef Schedule, ScheduledJobId JobId, int Attempt, long Fence, DateTimeOffset LeaseUntilUtc);
public enum JobDisposition { Completed, RetryScheduled, DeadLetter, StaleClaim }
public sealed record JobOutcome(JobDisposition Disposition, DateTimeOffset? NextAtUtc, string? Code);

// Tasks: EX-05
public interface IExternalOperation<in TRequest, TResponse>
{
    Task<ExternalOperationResult<TResponse>> InvokeAsync(
        TRequest input, InvocationScope scope, CancellationToken cancellationToken);
}

public sealed record InvocationScope(WorkspaceProject Project, string ActorId, string TraceId, string? IdempotencyKey = null);
public enum ExternalFailure
{
    Timeout, CircuitOpen, RemoteRejected, Unavailable, InvalidResponse, MissingCredential
}
public sealed record ExternalOperationResult<T>(T? Response, ExternalFailure? Failure, string? Code);

// Tasks: EX-06
public interface IExtensionBindingValidator
{
    ContractResult<ExtensionBinding> Resolve(
        ExtensionSlot slot, IReadOnlyList<ExtensionRegistration> registrations);
}

public interface IExtensionHandler<in TInput, TOutput>
{
    Task<ContractResult<TOutput>> InvokeAsync(
        TInput input, InvocationScope context, CancellationToken cancellationToken);
}

public enum ExtensionKind { Method, Validator }
public enum ExtensionLifetime { Transient, Scoped, Singleton }
public sealed record ExtensionSignature(IReadOnlyDictionary<string, string> InputTypes, string OutputType);
public sealed record ExtensionSlot(
    string Id, string Version, string ServiceKey, ExtensionKind Kind, ExtensionSignature Signature,
    string Scope, ExtensionLifetime RequiredLifetime);
public sealed record ExtensionRegistration(
    string SlotId, string SlotVersion, string ServiceKey, ExtensionKind Kind, ExtensionSignature Signature,
    string Scope, ExtensionLifetime Lifetime, string ImplementationId);
public sealed record ExtensionBinding(ExtensionSlot Slot, ExtensionRegistration Registration);

// Tasks: EX-07
/// <summary>Uses the caller's existing business transaction.</summary>
public interface IOutboxWriter
{
    Task<AppendOutcome> AppendAsync(OutboxEnvelope message, CancellationToken cancellationToken);
}

public interface IOutboxDispatcher
{
    Task<DispatchOutcome> DispatchAsync(OutboxClaim claim, CancellationToken cancellationToken);
}

/// <summary>Uses the consumer transaction shared with its local business effect.</summary>
public interface IInbox
{
    Task<bool> TryRecordAsync(
        WorkspaceProject scope, Guid messageId, string consumerId, CancellationToken cancellationToken);
}

public sealed record OutboxEnvelope(
    WorkspaceProject Scope, Guid MessageId, string CommandKey, string EventType, string EventVersion,
    JsonElement Payload, string TraceId, string? CorrelationId);
public sealed record OutboxClaim(OutboxEnvelope Message, int Attempt, long Fence, DateTimeOffset LeaseUntilUtc);
public enum AppendDisposition { Appended, AlreadyExists, Conflict }
public sealed record AppendOutcome(AppendDisposition Disposition, Guid MessageId);
public enum DispatchDisposition { Sent, RetryScheduled, DeadLetter, StaleClaim }
public sealed record DispatchOutcome(DispatchDisposition Disposition, DateTimeOffset? NextAtUtc, string? Code);
