using Microsoft.EntityFrameworkCore;

namespace BusinessForge.ControlApi.Persistence;

internal static class ProjectRevisionLock
{
    // Head updates and approvals share a transaction-scoped lock. It is not a process-local mutex.
    internal static Task AcquireAsync(
        MetadataDbContext db, Guid workspaceId, string projectId, CancellationToken cancellationToken)
    {
        var scope = "businessforge:project-revision:" + workspaceId.ToString("N") + ":" + projectId;
        return db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({scope}, 0))", cancellationToken);
    }
}
