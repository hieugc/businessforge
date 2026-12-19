using BusinessForge.ControlApi.Persistence.Models;
using Microsoft.EntityFrameworkCore;

namespace BusinessForge.ControlApi.Persistence;

internal static class AdminAndAuthModelConfiguration
{
    internal static void Configure(ModelBuilder modelBuilder)
    {
        var user = modelBuilder.Entity<ControlUserRecord>();
        user.ToTable("control_users");
        user.HasKey(x => x.Id);
        user.Property(x => x.Id).HasColumnName("id").HasMaxLength(100);
        user.Property(x => x.Username).HasColumnName("username").HasMaxLength(120).IsRequired();
        user.Property(x => x.NormalizedUsername).HasColumnName("normalized_username").HasMaxLength(120).IsRequired();
        user.Property(x => x.PasswordHash).HasColumnName("password_hash").HasMaxLength(500).IsRequired();
        user.Property(x => x.Role).HasColumnName("role").HasMaxLength(40).IsRequired();
        user.Property(x => x.DefaultWorkspaceId).HasColumnName("default_workspace_id");
        user.Property(x => x.CreatedAt).HasColumnName("created_at");
        user.HasIndex(x => x.NormalizedUsername).IsUnique();

        var membership = modelBuilder.Entity<WorkspaceMembershipRecord>();
        membership.ToTable("workspace_memberships");
        membership.HasKey(x => x.Id);
        membership.Property(x => x.Id).HasColumnName("id");
        membership.Property(x => x.WorkspaceId).HasColumnName("workspace_id");
        membership.Property(x => x.UserId).HasColumnName("user_id").HasMaxLength(100).IsRequired();
        membership.Property(x => x.Role).HasColumnName("role").HasMaxLength(40).IsRequired();
        membership.Property(x => x.AssignedAt).HasColumnName("assigned_at");
        membership.HasIndex(x => new { x.WorkspaceId, x.UserId }).IsUnique();

        var workspace = modelBuilder.Entity<WorkspaceDirectoryRecord>();
        workspace.ToTable("workspace_directory");
        workspace.HasKey(x => x.Id);
        workspace.Property(x => x.Id).HasColumnName("id");
        workspace.Property(x => x.Slug).HasColumnName("slug").HasMaxLength(100).IsRequired();
        workspace.Property(x => x.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        workspace.Property(x => x.Region).HasColumnName("region").HasMaxLength(64).IsRequired();
        workspace.Property(x => x.DefaultTargetStack).HasColumnName("default_target_stack").HasMaxLength(64).IsRequired();
        workspace.Property(x => x.OwnerUserId).HasColumnName("owner_user_id").HasMaxLength(100).IsRequired();
        workspace.Property(x => x.CreatedAt).HasColumnName("created_at");
        workspace.HasIndex(x => x.Slug).IsUnique();

        var release = modelBuilder.Entity<ProjectReleaseRecord>();
        release.ToTable("project_releases");
        release.HasKey(x => x.Id);
        release.Property(x => x.Id).HasColumnName("id");
        release.Property(x => x.WorkspaceId).HasColumnName("workspace_id");
        release.Property(x => x.ProjectId).HasColumnName("project_id").HasMaxLength(100).IsRequired();
        release.Property(x => x.VersionTag).HasColumnName("version_tag").HasMaxLength(64).IsRequired();
        release.Property(x => x.SourceJobId).HasColumnName("source_job_id");
        release.Property(x => x.ArtifactSha256).HasColumnName("artifact_sha256").HasMaxLength(64).IsRequired();
        release.Property(x => x.Status).HasColumnName("status").HasMaxLength(40).IsRequired();
        release.Property(x => x.CommitSha).HasColumnName("commit_sha").HasMaxLength(64);
        release.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(120).IsRequired();
        release.Property(x => x.CreatedAt).HasColumnName("created_at");
        release.HasIndex(x => new { x.WorkspaceId, x.ProjectId, x.VersionTag }).IsUnique();

        var repo = modelBuilder.Entity<ProjectRepositoryBindingRecord>();
        repo.ToTable("project_repository_bindings");
        repo.HasKey(x => x.Id);
        repo.Property(x => x.Id).HasColumnName("id");
        repo.Property(x => x.WorkspaceId).HasColumnName("workspace_id");
        repo.Property(x => x.ProjectId).HasColumnName("project_id").HasMaxLength(100).IsRequired();
        repo.Property(x => x.Provider).HasColumnName("provider").HasMaxLength(40).IsRequired();
        repo.Property(x => x.RepositoryFullName).HasColumnName("repository_full_name").HasMaxLength(200).IsRequired();
        repo.Property(x => x.DefaultBranch).HasColumnName("default_branch").HasMaxLength(100).IsRequired();
        repo.Property(x => x.ProjectRoot).HasColumnName("project_root").HasMaxLength(260).IsRequired();
        repo.Property(x => x.Version).HasColumnName("version").IsRequired();
        repo.Property(x => x.InstallationId).HasColumnName("installation_id");
        repo.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        repo.HasIndex(x => new { x.WorkspaceId, x.ProjectId }).IsUnique();

        var audit = modelBuilder.Entity<OpsRegistryAuditRecord>();
        audit.ToTable("ops_registry_audit_entries");
        audit.HasKey(x => x.Id);
        audit.Property(x => x.Id).HasColumnName("id");
        audit.Property(x => x.WorkspaceId).HasColumnName("workspace_id");
        audit.Property(x => x.Actor).HasColumnName("actor").HasMaxLength(120).IsRequired();
        audit.Property(x => x.Action).HasColumnName("action").HasMaxLength(120).IsRequired();
        audit.Property(x => x.Target).HasColumnName("target").HasMaxLength(200).IsRequired();
        audit.Property(x => x.Outcome).HasColumnName("outcome").HasMaxLength(64).IsRequired();
        audit.Property(x => x.RecordedAt).HasColumnName("recorded_at");
        audit.HasIndex(x => new { x.WorkspaceId, x.RecordedAt });

        var skill = modelBuilder.Entity<OpsRegistrySkillRecord>();
        skill.ToTable("ops_registry_skills");
        skill.HasKey(x => new { x.WorkspaceId, x.SkillId });
        skill.Property(x => x.SkillId).HasColumnName("skill_id").HasMaxLength(120);
        skill.Property(x => x.WorkspaceId).HasColumnName("workspace_id");
        skill.Property(x => x.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
        skill.Property(x => x.Version).HasColumnName("version").HasMaxLength(40).IsRequired();
        skill.Property(x => x.Enabled).HasColumnName("enabled");
        skill.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        var tool = modelBuilder.Entity<OpsRegistryToolRecord>();
        tool.ToTable("ops_registry_tools");
        tool.HasKey(x => new { x.WorkspaceId, x.ToolName });
        tool.Property(x => x.WorkspaceId).HasColumnName("workspace_id");
        tool.Property(x => x.ToolName).HasColumnName("tool_name").HasMaxLength(120);
        tool.Property(x => x.Kind).HasColumnName("kind").HasMaxLength(40).IsRequired();
        tool.Property(x => x.Description).HasColumnName("description").HasMaxLength(500).IsRequired();
        tool.Property(x => x.SchemaJson).HasColumnName("schema_json").HasColumnType("text").IsRequired();
        tool.Property(x => x.Version).HasColumnName("version");
        tool.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        var memory = modelBuilder.Entity<OpsRegistryMemoryRecord>();
        memory.ToTable("ops_registry_memory_entries");
        memory.HasKey(x => new { x.WorkspaceId, x.EntryKey });
        memory.Property(x => x.WorkspaceId).HasColumnName("workspace_id");
        memory.Property(x => x.EntryKey).HasColumnName("entry_key").HasMaxLength(160);
        memory.Property(x => x.Scope).HasColumnName("scope").HasMaxLength(64).IsRequired();
        memory.Property(x => x.ProjectId).HasColumnName("project_id").HasMaxLength(100);
        memory.Property(x => x.ValueJson).HasColumnName("value_json").HasColumnType("text").IsRequired();
        memory.Property(x => x.Version).HasColumnName("version");
        memory.Property(x => x.UpdatedAt).HasColumnName("updated_at");
    }
}
