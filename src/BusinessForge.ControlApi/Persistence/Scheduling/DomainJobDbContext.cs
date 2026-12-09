using Microsoft.EntityFrameworkCore;

namespace BusinessForge.ControlApi.Persistence.Scheduling;

/// <summary>Domain execution jobs are separate from source generation jobs and their leases.</summary>
public sealed class DomainJobDbContext(DbContextOptions<DomainJobDbContext> options) : DbContext(options)
{
    internal DbSet<DomainJobRow> Jobs => Set<DomainJobRow>();
    internal DbSet<ScheduleCursorRow> Cursors => Set<ScheduleCursorRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var job = modelBuilder.Entity<DomainJobRow>();
        job.ToTable("domain_scheduled_jobs");
        job.HasKey(item => item.Id);
        job.HasIndex(item => new { item.WorkspaceId, item.ProjectId, item.ScheduleId, item.OccurrenceUtc }).IsUnique();
        job.HasIndex(item => new { item.WorkspaceId, item.ProjectId, item.Status, item.DueAtUtc });
        job.Property(item => item.PayloadJson).HasColumnType("jsonb");

        var cursor = modelBuilder.Entity<ScheduleCursorRow>();
        cursor.ToTable("domain_schedule_cursors");
        cursor.HasKey(item => new { item.WorkspaceId, item.ProjectId, item.ScheduleId });
        cursor.Property(item => item.Fingerprint).HasMaxLength(64);
    }
}

internal sealed class DomainJobRow
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public required string ProjectId { get; set; }
    public required string ScheduleId { get; set; }
    public DateTimeOffset OccurrenceUtc { get; set; }
    public DateTimeOffset DueAtUtc { get; set; }
    public string Status { get; set; } = "ready";
    public int Attempt { get; set; }
    public long Fence { get; set; }
    public DateTimeOffset? LeaseUntilUtc { get; set; }
    public string? Worker { get; set; }
    public string? OutcomeCode { get; set; }
    public required string HandlerId { get; set; }
    public required string HandlerVersion { get; set; }
    public required string RevisionDigest { get; set; }
    public required string PayloadJson { get; set; }
}

internal sealed class ScheduleCursorRow
{
    public Guid WorkspaceId { get; set; }
    public required string ProjectId { get; set; }
    public required string ScheduleId { get; set; }
    public DateTimeOffset ThroughUtc { get; set; }
    public required string Fingerprint { get; set; }
}
