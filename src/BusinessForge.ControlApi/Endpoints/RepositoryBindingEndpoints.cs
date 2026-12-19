using BusinessForge.ControlApi.Auth.Authorization;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.Infrastructure.Persistence.Projects;
using PgRepoBindingRecord = BusinessForge.ControlApi.Persistence.Models.ProjectRepositoryBindingRecord;

namespace BusinessForge.ControlApi.Endpoints;

internal static class RepositoryBindingEndpoints
{
    internal sealed record RepositoryBindingPutRequest(
        string RemoteUrl,
        string Branch,
        string? ProjectRoot,
        long? ExpectedVersion);

    internal static void MapRepositoryBindingEndpoints(this WebApplication app)
    {
        app.MapGet("/api/projects/{projectId}/repository-binding", async (
            string projectId,
            ProjectRegistry registry,
            ProjectRepositoryBindingStore bindings,
            WorkspaceAccessor workspaceAccessor,
            IServiceProvider services,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var ws = workspaceAccessor.GetRequiredWorkspaceId();
                var project = await registry.GetAsync(ws, projectId, cancellationToken);
                if (project is null) return Results.NotFound();
                if (services.GetService<ControlApiAdminPostgresStore>() is { } pg)
                {
                    var pgBinding = await pg.GetRepoBindingAsync(ws, projectId, cancellationToken);
                    if (pgBinding is not null)
                    {
                        var root = string.IsNullOrWhiteSpace(pgBinding.ProjectRoot) ? $"generated-apps/{projectId}" : pgBinding.ProjectRoot;
                        return Results.Ok(new { pgBinding.ProjectId, RemoteUrl = pgBinding.RepositoryFullName, Branch = pgBinding.DefaultBranch, ProjectRoot = root, pgBinding.Version, pgBinding.UpdatedAt });
                    }
                }
                var binding = await bindings.GetAsync(ws, projectId, cancellationToken);
                return binding is null ? Results.NotFound() : Results.Ok(binding);
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        })
        .RequireAuthorization(PolicyClaims.RequireViewer);

        app.MapPut("/api/projects/{projectId}/repository-binding", async (
            string projectId,
            RepositoryBindingPutRequest request,
            ProjectRegistry registry,
            ProjectRepositoryBindingStore bindings,
            WorkspaceAccessor workspaceAccessor,
            IServiceProvider services,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var ws = workspaceAccessor.GetRequiredWorkspaceId();
                var project = await registry.GetAsync(ws, projectId, cancellationToken);
                if (project is null) return Results.NotFound();
                if (services.GetService<ControlApiAdminPostgresStore>() is { } pg)
                {
                    var projectRoot = string.IsNullOrWhiteSpace(request.ProjectRoot) ? $"generated-apps/{projectId}" : request.ProjectRoot.Trim();
                    var pgSaved = await pg.UpsertRepoBindingAsync(new PgRepoBindingRecord
                    {
                        Id = Guid.NewGuid(),
                        WorkspaceId = ws,
                        ProjectId = projectId,
                        Provider = "github",
                        RepositoryFullName = request.RemoteUrl.Trim(),
                        DefaultBranch = request.Branch.Trim(),
                        ProjectRoot = projectRoot,
                        UpdatedAt = DateTimeOffset.UtcNow,
                    }, cancellationToken, request.ExpectedVersion);
                    return Results.Ok(new
                    {
                        pgSaved.ProjectId,
                        RemoteUrl = pgSaved.RepositoryFullName,
                        Branch = pgSaved.DefaultBranch,
                        pgSaved.ProjectRoot,
                        pgSaved.Version,
                        pgSaved.UpdatedAt,
                    });
                }
                var saved = await bindings.SaveAsync(
                    ws, projectId, request.RemoteUrl, request.Branch,
                    request.ProjectRoot ?? $"generated-apps/{projectId}",
                    request.ExpectedVersion, cancellationToken);
                return Results.Ok(saved);
            }
            catch (RepositoryBindingConflictException exception)
            {
                return Results.Conflict(new { code = "REPOSITORY_BINDING_CONFLICT", error = exception.Message });
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        })
        .RequireAuthorization(PolicyClaims.RequireEditor);

        app.MapDelete("/api/projects/{projectId}/repository-binding", async (
            string projectId,
            ProjectRegistry registry,
            ProjectRepositoryBindingStore bindings,
            WorkspaceAccessor workspaceAccessor,
            IServiceProvider services,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var ws = workspaceAccessor.GetRequiredWorkspaceId();
                var project = await registry.GetAsync(ws, projectId, cancellationToken);
                if (project is null) return Results.NotFound();
                var deleted = await bindings.DeleteAsync(ws, projectId, cancellationToken);
                if (services.GetService<ControlApiOpsAndRepoPostgresStore>() is { } pgOps)
                    deleted |= await pgOps.DeleteRepoBindingAsync(ws, projectId, cancellationToken);
                return deleted ? Results.NoContent() : Results.NotFound();
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        })
        .RequireAuthorization(PolicyClaims.RequireAdmin);
    }
}
