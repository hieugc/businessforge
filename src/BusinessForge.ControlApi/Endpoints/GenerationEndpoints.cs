using BusinessForge.Domain.ArchitectureProfiles;
using BusinessForge.Application.Features.Projects;
using System;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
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

internal static class GenerationEndpoints
{
    internal static void MapGenerationEndpoints(this WebApplication app)
    {
        app.MapPost("/api/projects/{projectId}/generation-jobs", async (
            string projectId,
            HttpRequest request,
            CreateGenerationJobRequest body,
            ProjectRegistry projects,
            ArchitectureProfileCatalog profileCatalog,
            IConfiguration configuration,
            [FromServices] ProjectRevisionStore revisions,
            [FromServices] GenerationJobRegistry jobs,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken cancellationToken) =>
        {
            var workspaceId = workspaceAccessor.GetRequiredWorkspaceId();
            try
            {
                var settings = await projects.GetSettingsForGenerationAsync(workspaceId, projectId, cancellationToken);
                if (settings is null)
                    return Results.NotFound();
                var profile = profileCatalog.Resolve(settings.ArchitectureProfileId, settings.ArchitectureProfileVersion);
                var options = PinnedGenerationOptions.From(settings, configuration.GetValue<bool>("Generation:EnableStarterExecutor"));
                var head = await revisions.GetHeadAsync(workspaceId, projectId, cancellationToken);
                ManifestSnapshot? snapshot;
                if (head is null)
                {
                    if (configuration.GetValue<bool>("Generation:RequireDatabaseRevision"))
                        return Results.UnprocessableEntity(new { code = "RevisionRequired", error = "Save a database Business Definition revision before enqueueing generation." });
                    snapshot = await projects.GetManifestSnapshotAsync(workspaceId, projectId, cancellationToken);
                }
                else
                {
                    ProjectRegistry.ValidateManifestSnapshot(projectId, head.CanonicalSnapshot);
                    using var revisionDocument = JsonDocument.Parse(head.CanonicalSnapshot);
                    snapshot = new ManifestSnapshot(
                        revisionDocument.RootElement.GetProperty("schemaVersion").GetString()!,
                        head.Digest,
                        head.CanonicalSnapshot);
                }
                if (snapshot is null)
                    return Results.NotFound();
                if (!string.Equals(snapshot.Version, body.ManifestVersion, StringComparison.Ordinal)
                    || !string.Equals(snapshot.Sha256, body.ManifestSha256, StringComparison.OrdinalIgnoreCase))
                    return Results.UnprocessableEntity(new { error = "Manifest version or digest does not match the current project artifact." });
                if (!request.Headers.TryGetValue("Idempotency-Key", out var key) || key.Count != 1)
                    return Results.BadRequest(new { error = "A single Idempotency-Key header is required." });
                var (job, created) = await jobs.CreateAsync(workspaceId, key[0]!, projectId, snapshot.Version, snapshot.Sha256, snapshot.Content, profile, options, head?.Id, cancellationToken);
                var location = $"/api/generation-jobs/{job.Id:D}";
                return created
                    ? Results.Accepted(location, GenerationJobResponse.From(job))
                    : Results.Ok(GenerationJobResponse.From(job));
            }
            catch (UnsupportedGenerationOptionsException exception)
            {
                return Results.UnprocessableEntity(new { code = "UnsupportedGenerationOptions", error = exception.Message });
            }
            catch (IdempotencyConflictException)
            {
                return Results.Conflict(new { error = "Idempotency-Key was already used for a different request." });
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
            catch (InvalidOperationException)
            {
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }
        })
        .RequireAuthorization(PolicyClaims.RequireEditor);

        app.MapGet("/api/generation-jobs/{jobId:guid}", async (
            Guid jobId,
            [FromServices] GenerationJobRegistry jobs,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken cancellationToken) =>
        {
            var job = await jobs.GetAsync(workspaceAccessor.GetRequiredWorkspaceId(), jobId, cancellationToken);
            return job is null ? Results.NotFound() : Results.Ok(GenerationJobResponse.From(job));
        })
        .RequireAuthorization(PolicyClaims.RequireViewer);

        app.MapPost("/api/generation-jobs/{jobId:guid}/cancel", async (
            Guid jobId,
            [FromServices] GenerationJobRegistry jobs,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken cancellationToken) =>
        {
            var workspaceId = workspaceAccessor.GetRequiredWorkspaceId();
            var existing = await jobs.GetAsync(workspaceId, jobId, cancellationToken);
            if (existing is null)
                return Results.NotFound();
            if (!await jobs.CancelAsync(workspaceId, jobId, cancellationToken))
                return Results.Conflict(new { error = "Only pending or running generation jobs can be cancelled." });
            var updated = await jobs.GetAsync(workspaceId, jobId, cancellationToken);
            return Results.Ok(GenerationJobResponse.From(updated!));
        })
        .RequireAuthorization(PolicyClaims.RequireEditor);

        app.MapGet("/api/generation-jobs/{jobId:guid}/artifacts/{artifactId:guid}", async (
            Guid jobId,
            Guid artifactId,
            [FromServices] GenerationJobRegistry jobs,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken cancellationToken) =>
        {
            var artifact = await jobs.GetArtifactAsync(
                workspaceAccessor.GetRequiredWorkspaceId(), jobId, artifactId, cancellationToken);
            return artifact is null
                ? Results.NotFound()
                : Results.Ok(new GenerationArtifactResponse(artifact.Id, artifact.Kind, artifact.RelativePath, artifact.Sha256, artifact.SizeBytes));
        })
        .RequireAuthorization(PolicyClaims.RequireViewer);

        app.MapGet("/api/generation-jobs/{jobId:guid}/artifacts/{artifactId:guid}/content", async (
            Guid jobId,
            Guid artifactId,
            [FromServices] GenerationJobRegistry jobs,
            GenerationArtifactStore artifactStore,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken cancellationToken) =>
        {
            var workspaceId = workspaceAccessor.GetRequiredWorkspaceId();
            var artifact = await jobs.GetArtifactAsync(workspaceId, jobId, artifactId, cancellationToken);
            if (artifact is null)
                return Results.NotFound();
            try
            {
                var file = await artifactStore.OpenVerifiedReadAsync(workspaceId, artifact, cancellationToken);
                return Results.File(file.Content, file.ContentType, fileDownloadName: Path.GetFileName(artifact.RelativePath));
            }
            catch (IOException)
            {
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }
            catch (InvalidDataException)
            {
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }
        })
        .RequireAuthorization(PolicyClaims.RequireViewer);
    }
}
