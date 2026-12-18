using BusinessForge.ControlApi.Auth.Authorization;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.ControlApi.Persistence.Models;
using BusinessForge.Infrastructure.Persistence.Projects;

namespace BusinessForge.ControlApi.Endpoints;

internal static class ReleaseEndpoints
{
    internal sealed record CreateReleaseRequest(
        string VersionTag,
        Guid GenerationJobId,
        Guid ArtifactId,
        string ArtifactSha256,
        string? Notes);

    internal sealed record PublishReleaseRequest(long ExpectedVersion, string? CommitSha);

    internal static void MapReleaseEndpoints(this WebApplication app)
    {
        app.MapGet("/api/projects/{projectId}/releases", async (
            string projectId,
            ProjectRegistry registry,
            ProjectReleaseStore releases,
            WorkspaceAccessor workspaceAccessor,
            IServiceProvider services,
            CancellationToken ct) =>
        {
            try
            {
                var ws = workspaceAccessor.GetRequiredWorkspaceId();
                var project = await registry.GetAsync(ws, projectId, ct);
                if (project is null) return Results.NotFound();
                var fileRows = await releases.ListAsync(ws, projectId, ct);
                if (services.GetService<ControlApiAdminPostgresStore>() is { } pgStore)
                {
                    var pgRows = await pgStore.ListReleasesAsync(ws, projectId, ct);
                    if (pgRows.Count > 0 && fileRows.Count == 0)
                        return Results.Ok(pgRows);
                }
                return Results.Ok(fileRows);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        })
        .RequireAuthorization(PolicyClaims.RequireViewer);

        app.MapPost("/api/projects/{projectId}/releases", async (
            string projectId,
            CreateReleaseRequest req,
            ProjectRegistry registry,
            ProjectReleaseStore releases,
            WorkspaceAccessor workspaceAccessor,
            IServiceProvider services,
            CancellationToken ct) =>
        {
            try
            {
                var ws = workspaceAccessor.GetRequiredWorkspaceId();
                var project = await registry.GetAsync(ws, projectId, ct);
                if (project is null) return Results.NotFound();
                var created = await releases.CreateCandidateAsync(
                    ws, projectId, req.VersionTag, req.GenerationJobId, req.ArtifactId, req.ArtifactSha256, req.Notes ?? string.Empty, ct);
                if (services.GetService<ControlApiAdminPostgresStore>() is { } pgStore)
                {
                    await pgStore.AddReleaseAsync(new BusinessForge.ControlApi.Persistence.Models.ProjectReleaseRecord
                    {
                        Id = created.Id,
                        WorkspaceId = ws,
                        ProjectId = projectId,
                        VersionTag = created.VersionTag,
                        SourceJobId = req.GenerationJobId,
                        ArtifactSha256 = req.ArtifactSha256,
                        Status = created.Status,
                        CreatedBy = "api",
                        CreatedAt = DateTimeOffset.UtcNow,
                    }, ct);
                }
                return Results.Created($"/api/projects/{projectId}/releases/{created.Id:D}", created);
            }
            catch (ReleaseTagConflictException ex)
            {
                return Results.Conflict(new { code = "RELEASE_TAG_CONFLICT", error = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        })
        .RequireAuthorization(PolicyClaims.RequireEditor);

        app.MapPost("/api/projects/{projectId}/releases/{releaseId:guid}/publish", async (
            string projectId,
            Guid releaseId,
            PublishReleaseRequest req,
            ProjectRegistry registry,
            ProjectReleaseStore releases,
            ProjectRepositoryBindingStore bindings,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken ct) =>
        {
            try
            {
                var ws = workspaceAccessor.GetRequiredWorkspaceId();
                var project = await registry.GetAsync(ws, projectId, ct);
                if (project is null) return Results.NotFound();

                var release = await releases.GetAsync(ws, projectId, releaseId, ct);
                if (release is null) return Results.NotFound(new { error = "Release not found." });

                var binding = await bindings.GetAsync(ws, projectId, ct);
                if (binding is null)
                {
                    return Results.UnprocessableEntity(new
                    {
                        code = "REPOSITORY_BINDING_REQUIRED",
                        error = "Repository binding is required before publishing a product release.",
                    });
                }

                if (string.IsNullOrWhiteSpace(req.CommitSha))
                {
                    return Results.UnprocessableEntity(new
                    {
                        code = "PUBLICATION_RECEIPT_REQUIRED",
                        error = "Verified publication commit SHA from IMainPublisherPort is required.",
                    });
                }

                var updated = await releases.MarkPublishedAsync(ws, projectId, releaseId, req.ExpectedVersion, req.CommitSha, ct);
                return updated is null ? Results.NotFound() : Results.Ok(updated);
            }
            catch (ReleaseVersionConflictException ex)
            {
                return Results.Conflict(new { code = "RELEASE_VERSION_CONFLICT", error = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        })
        .RequireAuthorization(PolicyClaims.RequireAdmin);
    }
}
