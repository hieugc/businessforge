using BusinessForge.ControlApi.Persistence.Models;
using Microsoft.EntityFrameworkCore;

namespace BusinessForge.ControlApi.Persistence;

public sealed class ControlApiAdminPostgresStore(MetadataDbContext db)
{
    public async Task<ControlUserRecord> UpsertUserAsync(ControlUserRecord record, CancellationToken ct)
    {
        var existing = await db.ControlUsers.FirstOrDefaultAsync(x => x.Id == record.Id, ct);
        if (existing is null)
        {
            db.ControlUsers.Add(record);
        }
        else
        {
            existing.Username = record.Username;
            existing.NormalizedUsername = record.NormalizedUsername;
            existing.PasswordHash = record.PasswordHash;
            existing.Role = record.Role;
            existing.DefaultWorkspaceId = record.DefaultWorkspaceId;
        }
        await db.SaveChangesAsync(ct);
        return record;
    }

    public Task<ControlUserRecord?> FindUserByNormalizedNameAsync(string normalizedUsername, CancellationToken ct)
        => db.ControlUsers.AsNoTracking().FirstOrDefaultAsync(x => x.NormalizedUsername == normalizedUsername, ct);

    public async Task<WorkspaceDirectoryRecord> UpsertWorkspaceAsync(WorkspaceDirectoryRecord record, CancellationToken ct)
    {
        var existing = await db.WorkspaceDirectory.FirstOrDefaultAsync(x => x.Id == record.Id, ct);
        if (existing is null)
        {
            db.WorkspaceDirectory.Add(record);
        }
        else
        {
            existing.Name = record.Name;
            existing.Region = record.Region;
            existing.DefaultTargetStack = record.DefaultTargetStack;
        }
        await db.SaveChangesAsync(ct);
        return record;
    }

    public Task<List<WorkspaceDirectoryRecord>> ListWorkspacesAsync(CancellationToken ct)
        => db.WorkspaceDirectory.AsNoTracking().OrderBy(x => x.CreatedAt).ToListAsync(ct);

    public async Task<ProjectReleaseRecord> AddReleaseAsync(ProjectReleaseRecord record, CancellationToken ct)
    {
        db.ProjectReleases.Add(record);
        await db.SaveChangesAsync(ct);
        return record;
    }

    public Task<List<ProjectReleaseRecord>> ListReleasesAsync(Guid workspaceId, string projectId, CancellationToken ct)
        => db.ProjectReleases.AsNoTracking()
            .Where(x => x.WorkspaceId == workspaceId && x.ProjectId == projectId)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(ct);

    public async Task<ProjectRepositoryBindingRecord> UpsertRepoBindingAsync(ProjectRepositoryBindingRecord record, CancellationToken ct)
    {
        var existing = await db.ProjectRepositoryBindings
            .FirstOrDefaultAsync(x => x.WorkspaceId == record.WorkspaceId && x.ProjectId == record.ProjectId, ct);
        if (existing is null)
        {
            db.ProjectRepositoryBindings.Add(record);
        }
        else
        {
            existing.Provider = record.Provider;
            existing.RepositoryFullName = record.RepositoryFullName;
            existing.DefaultBranch = record.DefaultBranch;
            existing.InstallationId = record.InstallationId;
            existing.UpdatedAt = record.UpdatedAt;
        }
        await db.SaveChangesAsync(ct);
        return record;
    }

    public async Task<OpsRegistrySkillRecord> UpsertSkillAsync(OpsRegistrySkillRecord record, CancellationToken ct)
    {
        var existing = await db.OpsRegistrySkills
            .FirstOrDefaultAsync(x => x.WorkspaceId == record.WorkspaceId && x.SkillId == record.SkillId, ct);
        if (existing is null)
        {
            db.OpsRegistrySkills.Add(record);
        }
        else
        {
            existing.Name = record.Name;
            existing.Version = record.Version;
            existing.Enabled = record.Enabled;
            existing.UpdatedAt = record.UpdatedAt;
        }
        await db.SaveChangesAsync(ct);
        return record;
    }
}
