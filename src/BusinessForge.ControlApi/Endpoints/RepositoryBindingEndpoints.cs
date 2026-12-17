using BusinessForge.ControlApi.Auth.Authorization;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.Infrastructure.Persistence.Projects;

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
            CancellationToken cancellationToken) =>
        {
            try
            {
                var ws = workspaceAccessor.GetRequiredWorkspaceId();
                var project = await registry.GetAsync(ws, projectId, cancellationToken);
                if (project is null) return Results.NotFound();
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
            CancellationToken cancellationToken) =>
        {
            try
            {
                var ws = workspaceAccessor.GetRequiredWorkspaceId();
                var project = await registry.GetAsync(ws, projectId, cancellationToken);
                if (project is null) return Results.NotFound();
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
            CancellationToken cancellationToken) =>
        {
            try
            {
                var ws = workspaceAccessor.GetRequiredWorkspaceId();
                var project = await registry.GetAsync(ws, projectId, cancellationToken);
                if (project is null) return Results.NotFound();
                var deleted = await bindings.DeleteAsync(ws, projectId, cancellationToken);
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
