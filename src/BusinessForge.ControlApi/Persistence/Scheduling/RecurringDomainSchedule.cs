using System.Security.Cryptography;
using System.Text.Json;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Execution;
using Quartz;

namespace BusinessForge.ControlApi.Persistence.Scheduling;

public sealed record RecurringDomainSchedule(
    JobScheduleRef Reference, string Cron, string Zone, DateTimeOffset StartsAtUtc, ScheduledJobPayload Payload)
{
    internal CronExpression CreateCron()
    {
        if (PostgresScheduledJobDispatcher.Validate(Reference, Payload) is { } error)
            throw new InvalidOperationException(error);
        if (StartsAtUtc.Offset != TimeSpan.Zero || StartsAtUtc.Ticks % TimeSpan.TicksPerSecond != 0 ||
            StartsAtUtc.Year < 1970)
            throw new InvalidOperationException("Domain schedule start must be UTC at whole-second precision.");
        if (string.IsNullOrWhiteSpace(Zone) || Zone.Equals("Local", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("A fixed time-zone ID is required.");
        return new CronExpression(Cron) { TimeZone = TimeZoneInfo.FindSystemTimeZoneById(Zone) };
    }

    // A distinct schedule ID is required to change recurrence or its pinned input.
    internal string Fingerprint => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
        new { Cron, Zone, StartsAtUtc, Payload.HandlerId, Payload.HandlerVersion, Payload.RevisionDigest, Payload.Data })));
}

public sealed class DomainScheduleSettings
{
    public Guid WorkspaceId { get; init; }
    public string ProjectId { get; init; } = "";
    public string ScheduleId { get; init; } = "";
    public string Cron { get; init; } = "";
    public string Zone { get; init; } = "UTC";
    public DateTimeOffset StartsAtUtc { get; init; }
    public string HandlerId { get; init; } = "";
    public string HandlerVersion { get; init; } = "";
    public string RevisionDigest { get; init; } = "";
    public string PayloadJson { get; init; } = "{}";

    public RecurringDomainSchedule ToSchedule() => new(new(new WorkspaceProject(WorkspaceId, ProjectId), ScheduleId),
        Cron, Zone, StartsAtUtc, new(HandlerId, HandlerVersion, RevisionDigest,
            JsonSerializer.Deserialize<JsonElement>(PayloadJson)));
}
