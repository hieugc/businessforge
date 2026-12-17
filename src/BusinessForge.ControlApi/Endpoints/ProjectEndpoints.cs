using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Features.Projects.Validate;
using BusinessForge.Domain.ArchitectureProfiles;
using BusinessForge.Application.Features.Projects;
using System;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BusinessForge.ControlApi.Auth.Authorization;
using BusinessForge.ControlApi.Auth.Configuration;
using BusinessForge.ControlApi.Auth.Endpoints;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.Infrastructure.Persistence.Projects;
using BusinessForge.Infrastructure.Persistence.Projects.Migrations;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.ControlApi.Workers;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using OpenTelemetry.Trace;

namespace BusinessForge.ControlApi.Endpoints;

internal static class ProjectEndpoints
{
    internal static void MapProjectEndpoints(this WebApplication app)
    {
        app.MapGet("/api/projects", async (
            ProjectRegistry registry,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken cancellationToken) =>
            Results.Ok(await registry.ListAsync(workspaceAccessor.GetRequiredWorkspaceId(), cancellationToken)))
        .RequireAuthorization(PolicyClaims.RequireViewer);

        app.MapGet("/api/projects/{projectId}", async (
            string projectId,
            ProjectRegistry registry,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var project = await registry.GetAsync(
                    workspaceAccessor.GetRequiredWorkspaceId(), projectId, cancellationToken);
                return project is null ? Results.NotFound() : Results.Ok(project);
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        })
        .RequireAuthorization(PolicyClaims.RequireViewer);

        app.MapPost("/api/projects", async (
            CreateProjectRequest request,
            ProjectRegistry registry,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var project = await registry.CreateAsync(
                    workspaceAccessor.GetRequiredWorkspaceId(), request, cancellationToken);
                return Results.Created($"/api/projects/{project.Id}", project);
            }
            catch (ProjectAlreadyExistsException exception)
            {
                return Results.Conflict(new { error = exception.Message });
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        })
        .RequireAuthorization(PolicyClaims.RequireEditor);

        app.MapGet("/api/projects/{projectId}/manifest", async (
            string projectId,
            ProjectRegistry projects,
            [FromServices] ProjectRevisionStore revisions,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var workspaceId = workspaceAccessor.GetRequiredWorkspaceId();
                if (await projects.GetAsync(workspaceId, projectId, cancellationToken) is null)
                    return Results.NotFound();
                var head = await revisions.GetHeadAsync(workspaceId, projectId, cancellationToken);
                if (head is not null)
                {
                    ProjectRegistry.ValidateManifestSnapshot(projectId, head.CanonicalSnapshot);
                    using var document = JsonDocument.Parse(head.CanonicalSnapshot);
                    return Results.Ok(new ProjectManifestResponse(
                        projectId, document.RootElement.GetProperty("schemaVersion").GetString()!,
                        head.Id, head.Digest, head.CanonicalSnapshot));
                }
                var snapshot = await projects.GetManifestSnapshotAsync(workspaceId, projectId, cancellationToken);
                return snapshot is null
                    ? Results.NotFound()
                    : Results.Ok(new ProjectManifestResponse(projectId, snapshot.Version, null, snapshot.Sha256, snapshot.Content));
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        })
        .RequireAuthorization(PolicyClaims.RequireViewer);

        app.MapGet("/api/projects/{projectId}/revisions/head", async (
            string projectId,
            ProjectRegistry projects,
            [FromServices] ProjectRevisionStore revisions,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var workspaceId = workspaceAccessor.GetRequiredWorkspaceId();
                if (await projects.GetAsync(workspaceId, projectId, cancellationToken) is null)
                    return Results.NotFound();
                var head = await revisions.GetHeadAsync(workspaceId, projectId, cancellationToken);
                return head is null ? Results.NoContent() : Results.Ok(head);
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        })
        .RequireAuthorization(PolicyClaims.RequireViewer);

        app.MapGet("/api/projects/{projectId}/revisions/{revisionId:guid}", async (
            string projectId,
            Guid revisionId,
            ProjectRegistry projects,
            [FromServices] ProjectRevisionStore revisions,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var workspaceId = workspaceAccessor.GetRequiredWorkspaceId();
                if (await projects.GetAsync(workspaceId, projectId, cancellationToken) is null)
                    return Results.NotFound();

                // History can expose data since removed from the current definition.
                // Require an editor and scope both identifiers to the authenticated workspace.
                var revision = await revisions.GetAsync(workspaceId, projectId, revisionId, cancellationToken);
                return revision is null ? Results.NotFound() : Results.Ok(revision);
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        })
        .RequireAuthorization(PolicyClaims.RequireEditor);

        app.MapPost("/api/projects/{projectId}/revisions/validate", async (
            string projectId,
            CommitProjectRevisionRequest request,
            ProjectRegistry projects,
            [FromServices] IProjectRevisionValidator validator,
            [FromServices] ProjectRevisionStore revisions,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var workspaceId = workspaceAccessor.GetRequiredWorkspaceId();
                if (await projects.GetAsync(workspaceId, projectId, cancellationToken) is null)
                    return Results.NotFound();
                ProjectRegistry.ValidateManifestSnapshot(projectId, request.CanonicalSnapshot);
                var digest = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(request.CanonicalSnapshot)));
                if (!string.Equals(digest, request.Digest, StringComparison.OrdinalIgnoreCase))
                    return Results.BadRequest(new
                    {
                        status = "rejected",
                        diagnostics = new[] { new { code = "REVISION_DIGEST_MISMATCH", path = "digest", message = "The snapshot does not match its SHA-256 digest." } }
                    });
                async Task<bool> IsStaleAsync() =>
                    (await revisions.GetHeadAsync(workspaceId, projectId, cancellationToken))?.Id != request.BaseRevisionId;
                if (await IsStaleAsync())
                    return Results.Conflict(new { status = "rejected", code = "REVISION_CONFLICT" });
                var validation = await validator.ValidateAsync(projectId, request.CanonicalSnapshot, cancellationToken);
                if (validation.Status == ProjectRevisionValidationStatus.Rejected)
                {
                    return Results.UnprocessableEntity(new
                    {
                        status = "rejected",
                        code = "MANIFEST_SEMANTIC_INVALID",
                        diagnostics = validation.Diagnostics
                    });
                }
                if (validation.Status != ProjectRevisionValidationStatus.Accepted)
                {
                    return Results.Json(new
                    {
                        status = "unavailable",
                        code = "MANIFEST_VALIDATOR_UNAVAILABLE",
                        diagnostics = validation.Diagnostics
                    }, statusCode: StatusCodes.Status503ServiceUnavailable);
                }
                if (await IsStaleAsync())
                    return Results.Conflict(new { status = "rejected", code = "REVISION_CONFLICT" });
                return Results.Ok(new { status = "accepted", diagnostics = validation.Diagnostics });
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new
                {
                    status = "rejected",
                    diagnostics = new[] { new { code = "INVALID_MANIFEST", path = "canonicalSnapshot", message = exception.Message } }
                });
            }
        })
        .RequireAuthorization(PolicyClaims.RequireEditor);

        app.MapPost("/api/projects/{projectId}/revisions", async (
            string projectId,
            CommitProjectRevisionRequest request,
            ProjectRegistry projects,
            [FromServices] ProjectRevisionStore revisions,
            [FromServices] IProjectRevisionValidator validator,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var workspaceId = workspaceAccessor.GetRequiredWorkspaceId();
                if (await projects.GetAsync(workspaceId, projectId, cancellationToken) is null)
                    return Results.NotFound();
                ProjectRegistry.ValidateManifestSnapshot(projectId, request.CanonicalSnapshot);
                var validation = await validator.ValidateAsync(projectId, request.CanonicalSnapshot, cancellationToken);
                if (validation.Status == ProjectRevisionValidationStatus.Rejected)
                    return Results.UnprocessableEntity(new
                    {
                        error = validation.Diagnostics.FirstOrDefault()?.Message ?? "Business Definition is invalid.",
                        code = "MANIFEST_SEMANTIC_INVALID",
                        diagnostics = validation.Diagnostics
                    });
                if (validation.Status != ProjectRevisionValidationStatus.Accepted)
                    return Results.Json(new
                    {
                        error = "Business Definition validation is temporarily unavailable.",
                        code = "MANIFEST_VALIDATOR_UNAVAILABLE"
                    }, statusCode: StatusCodes.Status503ServiceUnavailable);

                var revision = await revisions.CommitAsync(
                    workspaceId,
                    projectId,
                    request.BaseRevisionId,
                    request.CanonicalSnapshot,
                    request.Digest,
                    cancellationToken);
                return Results.Created($"/api/projects/{projectId}/revisions/{revision.Id}", revision);
            }
            catch (RevisionConflictException exception)
            {
                return Results.Conflict(new { code = "REVISION_CONFLICT", error = exception.Message });
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        })
        .RequireAuthorization(PolicyClaims.RequireEditor);

        app.MapGet("/api/projects/{projectId}/revisions/{revisionId:guid}/permission-review", async (
            string projectId,
            Guid revisionId,
            ProjectRegistry projects,
            [FromServices] ProjectRevisionStore revisions,
            [FromServices] IRevisionPermissionReader reader,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var workspaceId = workspaceAccessor.GetRequiredWorkspaceId();
                if (await projects.GetAsync(workspaceId, projectId, cancellationToken) is null)
                    return Results.NotFound();
                var revision = await revisions.GetAsync(workspaceId, projectId, revisionId, cancellationToken);
                if (revision is null)
                    return Results.NotFound();

                var parent = revision.ParentRevisionId is { } parentId
                    ? await revisions.GetAsync(workspaceId, projectId, parentId, cancellationToken)
                    : null;
                if (revision.ParentRevisionId.HasValue && parent is null)
                    return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);

                var diff = await reader.CompareAsync(projectId, parent?.CanonicalSnapshot,
                    revision.CanonicalSnapshot, cancellationToken);
                if (diff.Status == ContractStatus.Rejected)
                    return Results.UnprocessableEntity(new
                    {
                        error = "Saved permission definitions cannot be reviewed.",
                        code = "PERMISSION_REVIEW_INVALID", diagnostics = diff.Diagnostics
                    });
                if (diff.Status != ContractStatus.Success)
                    return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);

                var head = await revisions.GetHeadAsync(workspaceId, projectId, cancellationToken);
                return Results.Ok(new
                {
                    projectId, revisionId, revision.ParentRevisionId, revision.Digest,
                    headRevisionId = head?.Id, changes = diff.Value
                });
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        })
        .RequireAuthorization(PolicyClaims.RequireEditor);

        app.MapPost("/api/projects/{projectId}/revision-approvals", async (
            string projectId,
            ApproveRevisionRequest request,
            ClaimsPrincipal user,
            ProjectRegistry projects,
            [FromServices] IRevisionApprovalWriter writer,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken cancellationToken) =>
        {
            var actor = user.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? user.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
            if (!Guid.TryParse(actor, out var actorId) || actorId == Guid.Empty)
                return Results.Forbid();

            try
            {
                var workspaceId = workspaceAccessor.GetRequiredWorkspaceId();
                if (await projects.GetAsync(workspaceId, projectId, cancellationToken) is null)
                    return Results.NotFound();
                var outcome = await writer.ApproveAsync(
                    new(workspaceId, projectId), actorId, request, cancellationToken);
                if (outcome.Status == ContractStatus.Success)
                    return Results.Ok(outcome.Value);
                var reason = outcome.Diagnostics[0];
                return outcome.Status == ContractStatus.Conflict
                    ? Results.Conflict(new { code = reason.Code, error = reason.Message })
                    : Results.BadRequest(new { code = reason.Code, error = reason.Message });
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        })
        .RequireAuthorization(PolicyClaims.RequireAdmin);

        app.MapGet("/api/architecture-profiles", (ArchitectureProfileCatalog catalog) =>
            Results.Ok(catalog.ListAll()))
        .RequireAuthorization(PolicyClaims.RequireViewer);

        app.MapGet("/api/projects/{projectId}/settings", async (
            string projectId,
            ProjectRegistry registry,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var settings = await registry.GetSettingsAsync(
                    workspaceAccessor.GetRequiredWorkspaceId(), projectId, cancellationToken);
                return settings is null ? Results.NotFound() : Results.Ok(settings);
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        })
        .RequireAuthorization(PolicyClaims.RequireViewer);

        app.MapPut("/api/projects/{projectId}/settings", async (
            string projectId,
            ProjectSettings settings,
            ProjectRegistry registry,
            ArchitectureProfileCatalog profileCatalog,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                profileCatalog.Resolve(settings.ArchitectureProfileId, settings.ArchitectureProfileVersion);
                var updated = await registry.UpdateSettingsAsync(
                    workspaceAccessor.GetRequiredWorkspaceId(), projectId, settings, cancellationToken);
                return updated is null ? Results.NotFound() : Results.Ok(updated);
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        })
        .RequireAuthorization(PolicyClaims.RequireEditor);
    }
}
