using BusinessForge.ControlApi.Persistence.Models;
using Microsoft.EntityFrameworkCore;

namespace BusinessForge.ControlApi.Persistence;

public sealed class MetadataDbContext(DbContextOptions<MetadataDbContext> options) : DbContext(options)
{
    public DbSet<GenerationJob> GenerationJobs => Set<GenerationJob>();
    public DbSet<GenerationJobExecution> GenerationJobExecutions => Set<GenerationJobExecution>();
    public DbSet<GenerationArtifact> GenerationArtifacts => Set<GenerationArtifact>();
    public DbSet<ProjectRevision> ProjectRevisions => Set<ProjectRevision>();
    public DbSet<ProjectRevisionApproval> ProjectRevisionApprovals => Set<ProjectRevisionApproval>();
    public DbSet<SpecificationTask> SpecificationTasks => Set<SpecificationTask>();
    public DbSet<ImplementationTask> ImplementationTasks => Set<ImplementationTask>();
    public DbSet<AgentRecord> AgentRecords => Set<AgentRecord>();
    public DbSet<EvaluationModelEntry> EvaluationModels => Set<EvaluationModelEntry>();
    public DbSet<BenchmarkScenario> BenchmarkScenarios => Set<BenchmarkScenario>();
    public DbSet<EvaluationRun> EvaluationRuns => Set<EvaluationRun>();
    public DbSet<AgentExecutionEvent> AgentExecutionEvents => Set<AgentExecutionEvent>();
    public DbSet<WorkflowCheckpoint> WorkflowCheckpoints => Set<WorkflowCheckpoint>();
    public DbSet<ToolPermissionPolicy> ToolPermissionPolicies => Set<ToolPermissionPolicy>();
    public DbSet<ControlUserRecord> ControlUsers => Set<ControlUserRecord>();
    public DbSet<WorkspaceMembershipRecord> WorkspaceMemberships => Set<WorkspaceMembershipRecord>();
    public DbSet<WorkspaceDirectoryRecord> WorkspaceDirectory => Set<WorkspaceDirectoryRecord>();
    public DbSet<ProjectReleaseRecord> ProjectReleases => Set<ProjectReleaseRecord>();
    public DbSet<ProjectRepositoryBindingRecord> ProjectRepositoryBindings => Set<ProjectRepositoryBindingRecord>();
    public DbSet<OpsRegistryAuditRecord> OpsRegistryAuditEntries => Set<OpsRegistryAuditRecord>();
    public DbSet<OpsRegistrySkillRecord> OpsRegistrySkills => Set<OpsRegistrySkillRecord>();
    public DbSet<OpsRegistryToolRecord> OpsRegistryTools => Set<OpsRegistryToolRecord>();
    public DbSet<OpsRegistryMemoryRecord> OpsRegistryMemoryEntries => Set<OpsRegistryMemoryRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var job = modelBuilder.Entity<GenerationJob>();
        job.ToTable("generation_jobs");
        job.HasKey(item => item.Id);
        job.Property(item => item.Id).HasColumnName("id");
        job.Property(item => item.WorkspaceId).HasColumnName("workspace_id");
        job.Property(item => item.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(200).IsRequired();
        job.Property(item => item.ProjectId).HasColumnName("project_id").HasMaxLength(100).IsRequired();
        job.Property(item => item.RevisionId).HasColumnName("revision_id");
        job.Property(item => item.ManifestVersion).HasColumnName("manifest_version").HasMaxLength(100).IsRequired();
        job.Property(item => item.ManifestSha256).HasColumnName("manifest_sha256").HasMaxLength(64).IsRequired();
        job.Property(item => item.ManifestSnapshot).HasColumnName("manifest_snapshot").HasColumnType("text").IsRequired();
        job.Property(item => item.ArchitectureProfileId).HasColumnName("architecture_profile_id").HasMaxLength(100);
        job.Property(item => item.ArchitectureProfileVersion).HasColumnName("architecture_profile_version").HasMaxLength(50);
        job.Property(item => item.ArchitectureProfileSnapshot).HasColumnName("architecture_profile_snapshot").HasColumnType("text");
        job.Property(item => item.ArchitectureProfileSha256).HasColumnName("architecture_profile_sha256").HasMaxLength(64);
        job.Property(item => item.ToolchainSnapshot).HasColumnName("toolchain_snapshot").HasColumnType("text");
        job.Property(item => item.ToolchainSha256).HasColumnName("toolchain_sha256").HasMaxLength(64);
        job.Property(item => item.GenerationOptionsSnapshot).HasColumnName("generation_options_snapshot").HasColumnType("text");
        job.Property(item => item.GenerationOptionsSha256).HasColumnName("generation_options_sha256").HasMaxLength(64);
        job.Property(item => item.RequestFingerprint).HasColumnName("request_fingerprint").HasMaxLength(64).IsRequired();
        job.Property(item => item.Status).HasColumnName("status").HasMaxLength(32).IsRequired();
        job.Property(item => item.WorkerId).HasColumnName("worker_id").HasMaxLength(200);
        job.Property(item => item.AttemptCount).HasColumnName("attempt_count");
        job.Property(item => item.LeaseExpiresAt).HasColumnName("lease_expires_at");
        job.Property(item => item.FailureCode).HasColumnName("failure_code").HasMaxLength(100);
        job.Property(item => item.FailureDetail).HasColumnName("failure_detail").HasMaxLength(1000);
        job.Property(item => item.CreatedAt).HasColumnName("created_at");
        job.Property(item => item.ClaimedAt).HasColumnName("claimed_at");
        job.Property(item => item.CompletedAt).HasColumnName("completed_at");
        job.HasIndex(item => new { item.WorkspaceId, item.IdempotencyKey }).IsUnique();
        job.HasIndex(item => new { item.Status, item.CreatedAt });
        job.HasIndex(item => new { item.Status, item.LeaseExpiresAt });
        job.HasIndex(item => item.RevisionId);
        job.HasOne<ProjectRevision>().WithMany().HasForeignKey(item => item.RevisionId)
            .OnDelete(DeleteBehavior.Restrict);

        var revision = modelBuilder.Entity<ProjectRevision>();
        revision.ToTable("project_revisions");
        revision.HasKey(item => item.Id);
        revision.Property(item => item.Id).HasColumnName("id");
        revision.Property(item => item.WorkspaceId).HasColumnName("workspace_id");
        revision.Property(item => item.ProjectId).HasColumnName("project_id").HasMaxLength(100).IsRequired();
        revision.Property(item => item.ParentRevisionId).HasColumnName("parent_revision_id");
        revision.Property(item => item.BaseRevisionKey).HasColumnName("base_revision_key").HasMaxLength(32).IsRequired();
        revision.Property(item => item.Digest).HasColumnName("digest").HasMaxLength(64).IsRequired();
        revision.Property(item => item.CanonicalSnapshot).HasColumnName("canonical_snapshot").HasColumnType("text").IsRequired();
        revision.Property(item => item.CreatedAt).HasColumnName("created_at");
        revision.HasIndex(item => new { item.WorkspaceId, item.ProjectId, item.BaseRevisionKey })
            .IsUnique().HasDatabaseName("UX_project_revisions_workspace_project_base");
        revision.HasIndex(item => new { item.WorkspaceId, item.ProjectId, item.CreatedAt });

        var approval = modelBuilder.Entity<ProjectRevisionApproval>();
        approval.ToTable("project_revision_approvals");
        approval.HasKey(item => item.Id);
        approval.Property(item => item.Id).HasColumnName("id");
        approval.Property(item => item.WorkspaceId).HasColumnName("workspace_id");
        approval.Property(item => item.ProjectId).HasColumnName("project_id").HasMaxLength(100).IsRequired();
        approval.Property(item => item.RevisionId).HasColumnName("revision_id");
        approval.Property(item => item.Digest).HasColumnName("digest").HasMaxLength(64).IsRequired();
        approval.Property(item => item.ApprovedAt).HasColumnName("approved_at");
        approval.Property(item => item.ApprovedBy).HasColumnName("approved_by");
        approval.HasIndex(item => new { item.WorkspaceId, item.ProjectId, item.RevisionId })
            .IsUnique().HasDatabaseName("UX_project_revision_approvals_scope_revision");
        approval.HasOne<ProjectRevision>().WithMany().HasForeignKey(item => item.RevisionId)
            .OnDelete(DeleteBehavior.Restrict);

        var artifact = modelBuilder.Entity<GenerationArtifact>();
        artifact.ToTable("generation_artifacts");
        artifact.HasKey(item => item.Id);
        artifact.Property(item => item.Id).HasColumnName("id");
        artifact.Property(item => item.JobId).HasColumnName("job_id");
        artifact.Property(item => item.Kind).HasColumnName("kind").HasMaxLength(100).IsRequired();
        artifact.Property(item => item.RelativePath).HasColumnName("relative_path").HasMaxLength(1000).IsRequired();
        artifact.Property(item => item.Sha256).HasColumnName("sha256").HasMaxLength(64).IsRequired();
        artifact.Property(item => item.SizeBytes).HasColumnName("size_bytes");
        artifact.Property(item => item.CreatedAt).HasColumnName("created_at");
        artifact.HasOne(item => item.Job).WithMany(item => item.Artifacts)
            .HasForeignKey(item => item.JobId).OnDelete(DeleteBehavior.Cascade);
        artifact.HasIndex(item => new { item.JobId, item.RelativePath }).IsUnique();

        var execution = modelBuilder.Entity<GenerationJobExecution>();
        execution.ToTable("generation_job_executions");
        execution.HasKey(item => item.Id);
        execution.Property(item => item.Id).HasColumnName("id");
        execution.Property(item => item.JobId).HasColumnName("job_id");
        execution.Property(item => item.AttemptNumber).HasColumnName("attempt_number");
        execution.Property(item => item.WorkerId).HasColumnName("worker_id").HasMaxLength(200).IsRequired();
        execution.Property(item => item.Status).HasColumnName("status").HasMaxLength(32).IsRequired();
        execution.Property(item => item.StartedAt).HasColumnName("started_at");
        execution.Property(item => item.FinishedAt).HasColumnName("finished_at");
        execution.Property(item => item.FailureCode).HasColumnName("failure_code").HasMaxLength(100);
        execution.Property(item => item.FailureDetail).HasColumnName("failure_detail").HasMaxLength(1000);
        execution.HasOne(item => item.Job).WithMany(item => item.Executions)
            .HasForeignKey(item => item.JobId).OnDelete(DeleteBehavior.Cascade);
        execution.HasIndex(item => new { item.JobId, item.AttemptNumber }).IsUnique();

        AgentPlatformModelConfiguration.Configure(modelBuilder);
        AdminAndAuthModelConfiguration.Configure(modelBuilder);
    }
}
