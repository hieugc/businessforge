using BusinessForge.ControlApi.Persistence.Models;
using Microsoft.EntityFrameworkCore;

namespace BusinessForge.ControlApi.Persistence;

public sealed class MetadataDbContext(DbContextOptions<MetadataDbContext> options) : DbContext(options)
{
    public DbSet<GenerationJob> GenerationJobs => Set<GenerationJob>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var job = modelBuilder.Entity<GenerationJob>();
        job.ToTable("generation_jobs");
        job.HasKey(item => item.Id);
        job.Property(item => item.Id).HasColumnName("id");
        job.Property(item => item.WorkspaceId).HasColumnName("workspace_id");
        job.Property(item => item.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(200).IsRequired();
        job.Property(item => item.ProjectId).HasColumnName("project_id").HasMaxLength(100).IsRequired();
        job.Property(item => item.ManifestVersion).HasColumnName("manifest_version").HasMaxLength(100).IsRequired();
        job.Property(item => item.Status).HasColumnName("status").HasMaxLength(32).IsRequired();
        job.Property(item => item.WorkerId).HasColumnName("worker_id").HasMaxLength(200);
        job.Property(item => item.AttemptCount).HasColumnName("attempt_count");
        job.Property(item => item.CreatedAt).HasColumnName("created_at");
        job.Property(item => item.ClaimedAt).HasColumnName("claimed_at");
        job.Property(item => item.CompletedAt).HasColumnName("completed_at");
        job.HasIndex(item => new { item.WorkspaceId, item.IdempotencyKey }).IsUnique();
        job.HasIndex(item => new { item.Status, item.CreatedAt });
    }
}
